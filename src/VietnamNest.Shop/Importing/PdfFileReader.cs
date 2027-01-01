using System.Text;
using Clipper2Lib;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Importing;

/// <summary>
/// Reads the lines and filled areas of one page of a PDF, or of an Illustrator file, which holds one.
/// </summary>
internal sealed class PdfFileReader
{
    private const double MmPerPoint = 25.4 / 72;
    private const int MostForms = 20_000;

    private readonly RawDrawing drawing;
    private readonly PdfDocument document;
    private readonly HashSet<int> hiddenLayers;
    private readonly RectD page;
    private readonly Dictionary<PdfItem, PdfFontText?> fonts = new(ReferenceEqualityComparer.Instance);
    private readonly StringBuilder words = new();
    private int forms;
    private int clipped;

    private PdfFileReader(PdfDocument document, RectD page, RawDrawing drawing)
    {
        this.document = document;
        this.page = page;
        this.drawing = drawing;
        hiddenLayers = ReadHiddenLayers();
    }

    /// <summary>What q saves and Q brings back.</summary>
    private sealed record State(Affine Map, RectD Clip)
    {
        public string Fill { get; init; } = "#000000";
        public string Stroke { get; init; } = "#000000";
        public string FillSpace { get; init; } = "";
        public string StrokeSpace { get; init; } = "";
        public bool Dashed { get; init; }
        public int TextMode { get; init; }
        public PdfFontText? Font { get; init; }

        /// <summary>The last clipping outline: what a shading paints.</summary>
        public OutlineBuilder? ClipOutline { get; init; }
    }

    public static void Read(Stream file, RawDrawing drawing)
    {
        PdfDocument document;
        try
        {
            document = PdfReader.Open(file, PdfDocumentOpenMode.Import);
        }
        catch (PdfReaderException error) when (error.Message.Contains("password", StringComparison.OrdinalIgnoreCase))
        {
            throw new ImportStoppedException("File PDF có mật khẩu. Xin khách bản không khóa.", error);
        }

        drawing.PageCount = document.PageCount;
        var number = drawing.Settings.Page;
        if (number < 1 || number > document.PageCount)
            throw new ImportStoppedException($"File có {document.PageCount} trang, không có trang {number}.");

        var sheet = document.Pages[number - 1];
        var unit = Resolve(sheet.Elements["/UserUnit"]) is PdfReal or PdfInteger
            ? sheet.Elements.GetReal("/UserUnit")
            : 1;
        drawing.StatedUnit = "điểm PDF";
        drawing.MmPerUnit = drawing.Settings.MmPerUnit ?? MmPerPoint * (unit > 0 ? unit : 1);
        var box = sheet.MediaBoxReadOnly;
        var (left, bottom) = (Math.Min(box.X1, box.X2), Math.Min(box.Y1, box.Y2));
        var place = Affine.Scale(drawing.ScaleToMm, drawing.ScaleToMm).After(Affine.Move(-left, -bottom));
        var bounds = new RectD(0, 0, Math.Abs(box.X2 - box.X1) * drawing.ScaleToMm,
            Math.Abs(box.Y2 - box.Y1) * drawing.ScaleToMm);

        var reader = new PdfFileReader(document, bounds, drawing);
        reader.Run(reader.Steps(sheet), Inherited(sheet, "/Resources"), new State(place, bounds), "", 0);
        if (reader.clipped > 0)
            drawing.Notices.Add(new Notice(NoticeLevel.Warning,
                $"Có {reader.clipped} hình bị khung cắt xén (clip) che một phần, app lấy nguyên hình. "
                + "So lại với bản khách xem."));
    }

    private byte[] Steps(PdfPage sheet)
    {
        var contents = Resolve(sheet.Elements["/Contents"]);
        if (contents is PdfArray list)
        {
            var all = new List<byte>();
            foreach (var item in list.Elements.Items)
            {
                if (Resolve(item) is PdfDictionary part)
                    all.AddRange(Unpack(part));

                // Words never run over from one part into the next.
                all.Add((byte)'\n');
            }
            return [.. all];
        }
        return contents is PdfDictionary only ? Unpack(only) : [];
    }

    private byte[] Unpack(PdfDictionary dictionary) =>
        PdfStreams.Unpack(dictionary, drawing.Settings.Limits.MaxUnpackedBytes);

    private static PdfDictionary? Inherited(PdfDictionary sheet, string key)
    {
        for (var (at, depth) = (sheet, 0); at != null && depth < 32; depth++)
        {
            if (Resolve(at.Elements[key]) is PdfDictionary found)
                return found;
            at = Resolve(at.Elements["/Parent"]) as PdfDictionary;
        }
        return null;
    }

    internal static PdfItem? Resolve(PdfItem? item) => item is PdfReference reference ? reference.Value : item;

    private static PdfDictionary? Child(PdfDictionary? parent, string key) =>
        parent == null ? null : Resolve(parent.Elements[key]) as PdfDictionary;

    private static PdfItem? Resource(PdfDictionary? resources, string kind, string name) =>
        Child(resources, kind)?.Elements["/" + name];

    private HashSet<int> ReadHiddenLayers()
    {
        var hidden = new HashSet<int>();
        var start = Child(Child(document.Internals.Catalog, "/OCProperties"), "/D");
        if (start == null || Resolve(start.Elements["/OFF"]) is not PdfArray off)
            return hidden;
        foreach (var item in off.Elements.Items.OfType<PdfReference>())
            hidden.Add(item.ObjectNumber);
        return hidden;
    }

    /// <summary>A layer's name, and whether the file opens with it off.</summary>
    private (string Name, bool Hidden) LayerOf(PdfItem? item)
    {
        var name = (Resolve(item) as PdfDictionary)?.Elements.GetString("/Name") ?? "";
        return (name, item is PdfReference reference && hiddenLayers.Contains(reference.ObjectNumber));
    }

    private void Run(byte[] steps, PdfDictionary? resources, State state, string layer, int depth)
    {
        drawing.CheckDepth(depth);
        var scanner = new PdfContentScanner(steps);
        var operands = new List<PdfToken>();
        var saved = new Stack<State>();
        var layers = new Stack<(string Name, bool Hidden)>();
        layers.Push((layer, false));
        var outline = new OutlineBuilder(drawing.Curves, state.Map);
        var clip = false;

        double At(int i) => i < operands.Count ? operands[i].Number : 0;
        PointD Point(int i) => new(At(i), At(i + 1));
        string Word(int i) => i < operands.Count ? operands[i].Word : "";

        while (scanner.Next(operands) is { } step)
        {
            switch (step)
            {
                case "q":
                    saved.Push(state);
                    if (saved.Count > 100_000)
                        throw new ImportStoppedException("File PDF hỏng. Xuất lại PDF hoặc DXF.");
                    break;
                case "Q" when saved.Count > 0:
                    state = saved.Pop();
                    outline = new OutlineBuilder(drawing.Curves, state.Map);
                    break;
                case "cm":
                    state = state with { Map = state.Map.After(new Affine(At(0), At(1), At(2), At(3), At(4), At(5))) };
                    outline = new OutlineBuilder(drawing.Curves, state.Map);
                    break;
                case "m":
                    outline.MoveTo(Point(0));
                    break;
                case "l":
                    outline.LineTo(Point(0));
                    break;
                case "c":
                    outline.CurveTo(Point(0), Point(2), Point(4));
                    break;
                case "v":
                    outline.CurveTo(outline.Pen, Point(0), Point(2));
                    break;
                case "y":
                    outline.CurveTo(Point(0), Point(2), Point(2));
                    break;
                case "h":
                    outline.Close();
                    break;
                case "re":
                    outline.Rectangle(At(0), At(1), At(2), At(3));
                    break;
                case "W" or "W*":
                    clip = true;
                    break;
                case "f" or "F" or "f*" or "B" or "B*" or "b" or "b*" or "S" or "s" or "n":
                    if (step[0] is 'b' or 's')
                        outline.Close();
                    if (step != "n" && !layers.Peek().Hidden)
                        Paint(outline, state, step, layers.Peek().Name);
                    if (clip)
                        state = Clipped(state, outline);
                    clip = false;
                    outline = new OutlineBuilder(drawing.Curves, state.Map);
                    break;
                case "sh" when !layers.Peek().Hidden && state.ClipOutline is { IsEmpty: false } shape:
                    Paint(shape, state with { Fill = "màu chuyển" }, "f", layers.Peek().Name);
                    break;
                case "d":
                    var dashes = operands.FirstOrDefault().Items;
                    state = state with { Dashed = dashes?.Any(dash => dash.Number > 0) == true };
                    break;
                case "rg" or "g" or "k" or "sc" or "scn":
                    state = state with { Fill = ColorName(operands, state.FillSpace, state.Fill) };
                    break;
                case "RG" or "G" or "K" or "SC" or "SCN":
                    state = state with { Stroke = ColorName(operands, state.StrokeSpace, state.Stroke) };
                    break;
                case "cs":
                    state = state with { FillSpace = SpotColor(resources, Word(0)) };
                    break;
                case "CS":
                    state = state with { StrokeSpace = SpotColor(resources, Word(0)) };
                    break;
                case "BDC":
                    layers.Push(MarkedLayer(operands, resources, layers.Peek()));
                    break;
                case "BMC":
                    layers.Push(layers.Peek());
                    break;
                case "EMC" when layers.Count > 1:
                    layers.Pop();
                    break;
                case "Tf":
                    state = state with { Font = FontOf(Resolve(Resource(resources, "/Font", Word(0)))) };
                    break;
                case "Tr":
                    state = state with { TextMode = (int)At(0) };
                    break;
                case "Tj" or "TJ" or "'" or "\"":
                    if (!layers.Peek().Hidden && state.TextMode != 3)
                        ReadText(operands, state);
                    break;
                case "BI":
                    scanner.SkipInlineImage();
                    drawing.Images++;
                    break;
                case "Do":
                    PlaceObject(Resource(resources, "/XObject", Word(0)), resources, state, layers.Peek(), depth);
                    break;
            }
        }
        FinishText();
    }

    private void PlaceObject(PdfItem? item, PdfDictionary? resources, State state, (string Name, bool Hidden) layer,
        int depth)
    {
        if (Resolve(item) is not PdfDictionary placed || layer.Hidden)
            return;
        if (placed.Elements["/OC"] is { } own)
        {
            var (name, hidden) = LayerOf(own);
            if (hidden)
            {
                drawing.SkipHidden(name);
                return;
            }
            layer = (name.Length > 0 ? name : layer.Name, false);
        }

        if (placed.Elements.GetName("/Subtype") == "/Image")
        {
            drawing.Images++;
            return;
        }
        if (placed.Elements.GetName("/Subtype") != "/Form")
            return;
        if (++forms > MostForms)
            throw new ImportStoppedException("File PDF có quá nhiều nhóm hình. Bung nhóm rồi xuất lại.");

        var m = Reals(placed, "/Matrix");
        var map = m.Count == 6 ? state.Map.After(new Affine(m[0], m[1], m[2], m[3], m[4], m[5])) : state.Map;
        Run(Unpack(placed), Child(placed, "/Resources") ?? resources, state with { Map = map }, layer.Name, depth + 1);
    }

    private static List<double> Reals(PdfDictionary dictionary, string key) =>
        Resolve(dictionary.Elements[key]) is PdfArray array
            ? Enumerable.Range(0, array.Elements.Count).Select(array.Elements.GetReal).ToList()
            : [];

    private (string Name, bool Hidden) MarkedLayer(List<PdfToken> operands, PdfDictionary? resources,
        (string Name, bool Hidden) outer)
    {
        if (operands.Count < 2 || operands[0].Word != "OC")
            return outer;
        var (name, hidden) = LayerOf(Resource(resources, "/Properties", operands[1].Word));
        if (hidden && !outer.Hidden)
            drawing.SkipHidden(name);
        return (name.Length > 0 ? name : outer.Name, hidden || outer.Hidden);
    }

    private void Paint(OutlineBuilder outline, State state, string step, string layer)
    {
        var filled = step[0] is 'f' or 'F' or 'B' or 'b';
        var stroked = step[0] is 'B' or 'b' or 'S' or 's';
        var style = new PathStyle(layer, stroked ? state.Stroke : state.Fill, stroked && state.Dashed, filled, stroked,
            step.EndsWith('*'));
        foreach (var path in outline.Finish(style))
        {
            var bounds = Geo.Bounds([path.Points]);
            if (IsPageBackground(bounds, stroked))
                continue;
            if (IsOutside(bounds, state.Clip))
            {
                drawing.SkipHidden("nằm ngoài khung cắt xén");
                continue;
            }
            if (bounds.left < state.Clip.left - 0.1 || bounds.right > state.Clip.right + 0.1
                || bounds.top < state.Clip.top - 0.1 || bounds.bottom > state.Clip.bottom + 0.1)
                clipped++;
            drawing.Add(path);
        }
    }

    // Many programs paint the whole sheet of paper first.
    private bool IsPageBackground(RectD bounds, bool stroked) =>
        !stroked && bounds.left <= page.left + 0.5 && bounds.right >= page.right - 0.5
        && bounds.top <= page.top + 0.5 && bounds.bottom >= page.bottom - 0.5;

    private static bool IsOutside(RectD bounds, RectD clip) =>
        bounds.right < clip.left || bounds.left > clip.right || bounds.bottom < clip.top || bounds.top > clip.bottom;

    private static State Clipped(State state, OutlineBuilder outline)
    {
        if (outline.IsEmpty)
            return state;
        var bounds = Geo.Bounds(outline.Traced);
        return state with
        {
            ClipOutline = outline,
            Clip = new RectD(Math.Max(bounds.left, state.Clip.left), Math.Max(bounds.top, state.Clip.top),
                Math.Min(bounds.right, state.Clip.right), Math.Min(bounds.bottom, state.Clip.bottom)),
        };
    }

    // A spot color such as "CutContour" says what the line is for, so its name is kept.
    private static string SpotColor(PdfDictionary? resources, string name) =>
        Resolve(Resource(resources, "/ColorSpace", name)) is PdfArray { Elements.Count: > 1 } space
        && space.Elements.GetName(0) == "/Separation"
            ? space.Elements.GetName(1).TrimStart('/')
            : "";

    private static string ColorName(List<PdfToken> operands, string spot, string before)
    {
        if (spot.Length > 0)
            return spot;
        var parts = operands.Where(operand => operand.Kind == PdfTokenKind.Number).Select(operand => operand.Number)
            .ToList();
        return parts.Count switch
        {
            1 => Hex(parts[0], parts[0], parts[0]),
            3 => Hex(parts[0], parts[1], parts[2]),
            4 => Hex((1 - parts[0]) * (1 - parts[3]), (1 - parts[1]) * (1 - parts[3]), (1 - parts[2]) * (1 - parts[3])),
            _ => operands.Count > 0 ? "hoa văn" : before,
        };
    }

    private static string Hex(double red, double green, double blue) =>
        "#" + string.Concat(new[] { red, green, blue }.Select(part =>
            ((int)Math.Clamp(Math.Round(part * 255), 0, 255)).ToString("X2")));

    private PdfFontText? FontOf(PdfItem? font)
    {
        if (font == null)
            return null;
        if (!fonts.TryGetValue(font, out var known))
            fonts.Add(font, known = PdfFontText.Read(font, Unpack));
        return known;
    }

    private void ReadText(List<PdfToken> operands, State state)
    {
        foreach (var operand in operands.SelectMany(operand => operand.Items ?? [operand]))
        {
            if (operand.Bytes is { } bytes)
                words.Append(state.Font?.Decode(bytes) ?? PdfFontText.Plain(bytes));
        }

        // One step may hold a word, a letter or a line; a break keeps lines apart well enough to read.
        words.Append(' ');
        if (words.Length > 60)
            FinishText();
    }

    private void FinishText()
    {
        drawing.AddText(words.ToString());
        words.Clear();
    }
}
