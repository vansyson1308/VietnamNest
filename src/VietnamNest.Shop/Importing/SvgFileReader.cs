using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Clipper2Lib;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Importing;

/// <summary>
/// Reads the shapes of an SVG with their fill. OpenNest's reader keeps centerlines only and merges
/// lines that overlap, which would hide what the shop wants to know about the file.
/// </summary>
internal sealed class SvgFileReader
{
    private const double MmPerInch = 25.4;
    private const double CssPixels = 96;

    // Illustrator counts 72 of its pixels to the inch.
    private const double IllustratorPixels = 72;

    private static readonly RectD Everywhere = new(-1e9, -1e9, 1e9, 1e9);

    private static readonly TimeSpan RegexTime = TimeSpan.FromSeconds(1);

    private static readonly Regex LengthPattern = new(
        @"^\s*([+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?)\s*([a-zA-Z%]*)\s*$",
        RegexOptions.CultureInvariant, RegexTime);

    private static readonly Regex TransformPattern = new(@"([a-zA-Z]+)\s*\(([^)]*)\)",
        RegexOptions.CultureInvariant, RegexTime);

    private static readonly Regex IllustratorName = new(@"^(?:Layer|L[oớ]p)_(?:x0020_)?\d*$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, RegexTime);

    private static readonly HashSet<string> Definitions =
    [
        "clipPath", "defs", "desc", "filter", "linearGradient", "marker", "mask", "metadata", "pattern",
        "radialGradient", "script", "style", "symbol", "title", "namedview",
    ];

    private readonly RawDrawing drawing;
    private readonly XElement root;
    private readonly SvgStyles styles;
    private readonly Dictionary<string, XElement> byId = [];
    private readonly HashSet<XElement> activeUses = [];

    /// <summary>The whole drawing area in millimeters, or everywhere when the file does not say.</summary>
    private RectD paper = Everywhere;

    /// <summary>What an element passes to its children. The clip is in millimeters on the page.</summary>
    private readonly record struct Look(string Fill, string Stroke, string StrokeWidth, bool Dashed, bool Visible,
        string Layer, int Depth, RectD Clip);

    private SvgFileReader(XElement root, RawDrawing drawing)
    {
        this.root = root;
        this.drawing = drawing;
        styles = new SvgStyles(root);
        foreach (var element in root.DescendantsAndSelf())
        {
            if (element.Attribute("id") is { } id)
                byId.TryAdd(id.Value, element);
        }
    }

    public static void Read(Stream file, RawDrawing drawing)
    {
        var root = Load(file);
        var reader = new SvgFileReader(root, drawing);
        var page = reader.Page();
        reader.paper = reader.Paper(page);
        reader.WalkChildren(root, page, new Look("black", "none", "1", false, true, "", 0, Everywhere));
    }

    private static XElement Load(Stream file)
    {
        // Old Illustrator files declare names in a DTD. It may be read but may not fetch or grow without end.
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Parse,
            XmlResolver = null,
            MaxCharactersFromEntities = 1_000_000,
        };
        using var reader = XmlReader.Create(file, settings);
        var root = XDocument.Load(reader).Root;
        return root?.Name.LocalName == "svg"
            ? root
            : throw new ImportStoppedException(
                "File không phải SVG. Mở bằng phần mềm đã vẽ rồi xuất lại SVG hoặc DXF.");
    }

    // The map from the root's user units to millimeters, Y up.
    private Affine Page()
    {
        var width = Physical(root.Attribute("width")?.Value);
        var height = Physical(root.Attribute("height")?.Value);
        var box = Numbers(root.Attribute("viewBox")?.Value);
        var hasBox = box.Count == 4 && box[2] > 0 && box[3] > 0;
        var (x, y) = (1.0, 1.0);
        if (drawing.Settings.MmPerUnit is { } given)
        {
            (x, y) = (given, given);
        }
        else if (width == null && height == null)
        {
            var isIllustrator = root.Document!.Nodes().OfType<XComment>()
                .Concat(root.Nodes().OfType<XComment>())
                .Any(comment => comment.Value.Contains("Illustrator", StringComparison.OrdinalIgnoreCase));
            x = y = MmPerInch / (isIllustrator ? IllustratorPixels : CssPixels) * PixelsPerUnit(box, hasBox);
            drawing.StatedUnit = "px";
            drawing.SizeIsStated = false;
        }
        else if (!hasBox)
        {
            x = y = MmPerInch / CssPixels;
        }
        else
        {
            var (across, up) = (width / box[2] ?? double.MaxValue, height / box[3] ?? double.MaxValue);
            var stretched = root.Attribute("preserveAspectRatio")?.Value.TrimStart().StartsWith("none") == true;
            (x, y) = stretched && width != null && height != null
                ? (across, up)
                : (Math.Min(across, up), Math.Min(across, up));
        }

        drawing.MmPerUnit = x;
        var scale = drawing.Settings.Scale;
        return Affine.Scale(x * scale, -y * scale);
    }

    private RectD Paper(Affine page)
    {
        var box = Numbers(root.Attribute("viewBox")?.Value);
        if (box.Count != 4 || box[2] <= 0 || box[3] <= 0)
            return Everywhere;
        return Geo.Bounds([[page.Apply(box[0], box[1]), page.Apply(box[0] + box[2], box[1] + box[3])]]);
    }

    private double PixelsPerUnit(List<double> box, bool hasBox) =>
        hasBox && Number(root.Attribute("width")?.Value) is { } width and > 0 ? width / box[2] : 1;

    private void WalkChildren(XElement parent, Affine map, Look look)
    {
        drawing.CheckDepth(look.Depth);
        foreach (var child in parent.Elements())
        {
            if (child.Name.Namespace == root.Name.Namespace && !Definitions.Contains(child.Name.LocalName))
                Walk(child, map, look with { Depth = look.Depth + 1 });
        }
    }

    private void Walk(XElement element, Affine map, Look look)
    {
        if (styles.Of(element, "display") == "none" || Number(styles.Of(element, "opacity")) == 0)
        {
            if (element.Name.LocalName == "g")
                drawing.SkipHidden(LayerName(element) ?? "ẩn");
            return;
        }

        look = look with
        {
            Fill = styles.Of(element, "fill") ?? look.Fill,
            Stroke = styles.Of(element, "stroke") ?? look.Stroke,
            StrokeWidth = styles.Of(element, "stroke-width") ?? look.StrokeWidth,
            Dashed = styles.Of(element, "stroke-dasharray") is { } dash ? IsDash(dash) : look.Dashed,
            Visible = styles.Of(element, "visibility") is { } shown ? shown == "visible" : look.Visible,
        };
        map = map.After(Transform(element.Attribute("transform")?.Value));
        if (styles.Of(element, "clip-path") is { } frame && frame != "none")
            look = look with { Clip = Overlap(look.Clip, ClipBounds(frame, map)) };
        if (styles.Of(element, "mask") is { } mask && mask != "none")
            drawing.Skip("mặt nạ che hình (mask), app lấy nguyên hình. So lại với bản khách xem");
        switch (element.Name.LocalName)
        {
            case "g" or "a" or "switch":
                WalkChildren(element, map, look with { Layer = LayerName(element) ?? look.Layer });
                break;
            case "svg":
                WalkChildren(element, map.After(Window(element)), look);
                break;
            case "use":
                WalkUse(element, map, look);
                break;
            case "text":
                if (look.Visible)
                    drawing.AddText(element.Value);
                break;
            case "image":
                drawing.Images++;
                break;
            case "foreignObject":
                drawing.Skip("khung chữ kiểu trang web");
                break;
            default:
                Draw(element, map, look);
                break;
        }
    }

    /// <summary>Where a clipping frame lets its shapes show; everywhere when it cannot be measured.</summary>
    private RectD ClipBounds(string link, Affine map)
    {
        var (from, to) = (link.IndexOf('#'), link.LastIndexOf(')'));
        if (from < 0 || to < from || !byId.TryGetValue(link[(from + 1)..to].Trim('"', '\'', ' '), out var frame)
            || frame.Attribute("clipPathUnits")?.Value == "objectBoundingBox")
            return Everywhere;
        map = map.After(Transform(frame.Attribute("transform")?.Value));
        var traced = new PathsD();
        foreach (var child in frame.Elements())
        {
            var place = map.After(Transform(child.Attribute("transform")?.Value));
            var shape = child;
            if (child.Name.LocalName == "use")
            {
                var target = child.Attributes().FirstOrDefault(item => item.Name.LocalName == "href")?.Value ?? "";
                if (!byId.TryGetValue(target.TrimStart('#'), out shape))
                    continue;
                place = place.After(Affine.Move(Number(child, "x") ?? 0, Number(child, "y") ?? 0))
                    .After(Transform(shape.Attribute("transform")?.Value));
            }
            var outline = new OutlineBuilder(drawing.Curves, place);
            if (Trace(shape, outline))
                traced.AddRange(outline.Traced);
        }
        return traced.Any(path => path.Count > 1) ? Geo.Bounds(traced) : Everywhere;
    }

    private static RectD Overlap(RectD a, RectD b) => new(Math.Max(a.left, b.left), Math.Max(a.top, b.top),
        Math.Min(a.right, b.right), Math.Min(a.bottom, b.bottom));

    private static bool IsDash(string value) =>
        value != "none" && Numbers(value).Any(length => length > 0);

    // Inkscape and Corel name layers in their own way; Illustrator gives its layers an id at the top level.
    private string? LayerName(XElement group)
    {
        var label = group.Attribute("data-layer")?.Value
            ?? group.Attribute("data-name")?.Value
            ?? group.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName == "label")?.Value;
        if (label == null && group.Parent == root)
            label = group.Attribute("id")?.Value;
        return string.IsNullOrWhiteSpace(label) || label.Length > 60 || IllustratorName.IsMatch(label)
            ? null
            : label.Replace("_x0020_", " ").Trim();
    }

    private void WalkUse(XElement use, Affine map, Look look)
    {
        var target = use.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName == "href")?.Value;
        if (target == null || !target.StartsWith('#') || !byId.TryGetValue(target[1..], out var element)
            || !activeUses.Add(element))
            return;

        var placed = map.After(Affine.Move(Number(use, "x") ?? 0, Number(use, "y") ?? 0));
        var inside = look with { Depth = look.Depth + 1 };
        drawing.CheckDepth(inside.Depth);
        if (element.Name.LocalName == "symbol")
            WalkChildren(element, placed.After(Window(element, use)), inside);
        else
            Walk(element, placed, inside);
        activeUses.Remove(element);
    }

    // An inner page, or a symbol sized by the use that places it: its view box fitted to its size and centered.
    private static Affine Window(XElement element, XElement? use = null)
    {
        var (x, y) = use == null ? (Number(element, "x") ?? 0, Number(element, "y") ?? 0) : (0, 0);
        var box = Numbers(element.Attribute("viewBox")?.Value);
        if (box.Count != 4 || box[2] <= 0 || box[3] <= 0)
            return Affine.Move(x, y);
        var width = Number(use ?? element, "width") ?? Number(element, "width") ?? box[2];
        var height = Number(use ?? element, "height") ?? Number(element, "height") ?? box[3];
        var scale = Math.Min(width / box[2], height / box[3]);
        return Affine.Move(x + (width - box[2] * scale) / 2, y + (height - box[3] * scale) / 2)
            .After(Affine.Scale(scale, scale))
            .After(Affine.Move(-box[0], -box[1]));
    }

    private void Draw(XElement element, Affine map, Look look)
    {
        var hasFill = look.Fill is not ("none" or "transparent");
        var hasStroke = look.Stroke is not ("none" or "transparent");
        if (!look.Visible || !hasFill && !hasStroke)
        {
            drawing.SkipHidden("nét không màu");
            return;
        }

        var outline = new OutlineBuilder(drawing.Curves, map);
        if (!Trace(element, outline))
            return;
        var style = new PathStyle(look.Layer, SvgStyles.ColorName(hasStroke ? look.Stroke : look.Fill),
            hasStroke && look.Dashed, hasFill, hasStroke, styles.Of(element, "fill-rule") == "evenodd");
        if (hasStroke)
            drawing.NoteStroke((Number(look.StrokeWidth) ?? 1) * map.Size);
        foreach (var path in outline.Finish(style))
        {
            if (hasStroke || style.Color != RawDrawing.White || !RawDrawing.Covers(Geo.Bounds([path.Points]), paper))
                drawing.Add(path, look.Clip);
        }
    }

    private bool Trace(XElement element, OutlineBuilder outline)
    {
        double Of(string name) => Number(element, name) ?? 0;
        switch (element.Name.LocalName)
        {
            case "path":
                new SvgPathReader(element.Attribute("d")?.Value ?? "", outline).Read();
                return true;
            case "line":
                outline.MoveTo(new PointD(Of("x1"), Of("y1")));
                outline.LineTo(new PointD(Of("x2"), Of("y2")));
                return true;
            case "polyline" or "polygon":
                var numbers = Numbers(element.Attribute("points")?.Value);
                for (var i = 0; i + 1 < numbers.Count; i += 2)
                {
                    var point = new PointD(numbers[i], numbers[i + 1]);
                    if (i == 0)
                        outline.MoveTo(point);
                    else
                        outline.LineTo(point);
                }
                if (element.Name.LocalName == "polygon")
                    outline.Close();
                return true;
            case "circle":
                outline.Ellipse(new PointD(Of("cx"), Of("cy")), Of("r"), Of("r"));
                return true;
            case "ellipse":
                outline.Ellipse(new PointD(Of("cx"), Of("cy")), Of("rx"), Of("ry"));
                return true;
            case "rect":
                var (rx, ry) = (Number(element, "rx"), Number(element, "ry"));
                outline.Rectangle(Of("x"), Of("y"), Of("width"), Of("height"), rx ?? ry ?? 0, ry ?? rx ?? 0);
                return true;
            default:
                drawing.Skip($"đối tượng SVG <{element.Name.LocalName}> không đọc được");
                return false;
        }
    }

    private static Affine Transform(string? text)
    {
        var map = Affine.Identity;
        if (string.IsNullOrWhiteSpace(text))
            return map;
        foreach (Match match in TransformPattern.Matches(text))
        {
            var n = Numbers(match.Groups[2].Value);
            double At(int i, double missing = 0) => i < n.Count ? n[i] : missing;
            const double degree = Math.PI / 180;
            map = map.After(match.Groups[1].Value switch
            {
                "matrix" when n.Count == 6 => new Affine(n[0], n[1], n[2], n[3], n[4], n[5]),
                "translate" => Affine.Move(At(0), At(1)),
                "scale" => Affine.Scale(At(0, 1), At(1, At(0, 1))),
                "rotate" => Affine.Move(At(1), At(2)).After(Affine.Turn(At(0) * degree))
                    .After(Affine.Move(-At(1), -At(2))),
                "skewX" => new Affine(1, 0, Math.Tan(At(0) * degree), 1, 0, 0),
                "skewY" => new Affine(1, Math.Tan(At(0) * degree), 0, 1, 0, 0),
                _ => Affine.Identity,
            });
        }
        return map;
    }

    internal static List<double> Numbers(string? text)
    {
        var numbers = new List<double>();
        var scanner = new SvgPathReader(text ?? "", null);
        while (scanner.TryNumber(out var value))
            numbers.Add(value);
        return numbers;
    }

    private static double? Number(XElement element, string name) => Number(element.Attribute(name)?.Value);

    // In user units; a share of the page has no meaning for a cut and counts as missing.
    private static double? Number(string? text)
    {
        if (!Measure(text, out var value, out var unit))
            return null;
        return unit is "" or "px" ? value : MmPer(unit) is { } mm ? value * mm * CssPixels / MmPerInch : null;
    }

    private static double? Physical(string? text) =>
        Measure(text, out var value, out var unit) && value > 0 ? value * MmPer(unit) : null;

    private static bool Measure(string? text, out double value, out string unit)
    {
        var match = LengthPattern.Match(text ?? "");
        unit = match.Groups[2].Value;
        value = 0;
        return match.Success
            && double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private static double? MmPer(string unit) => unit switch
    {
        "mm" => 1,
        "cm" => 10,
        "in" => MmPerInch,
        "pt" => MmPerInch / 72,
        "pc" => MmPerInch / 6,
        "Q" => 0.25,
        _ => null,
    };
}
