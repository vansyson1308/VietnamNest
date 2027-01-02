using Clipper2Lib;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Documents;

/// <summary>
/// The sign at full size to tape on the wall: outlines, the code of every loose piece, fixing holes and a
/// level line. Small sheets come with a plan of how they join.
/// </summary>
internal sealed class InstallTemplate
{
    private const double ScaleBarMm = 100;
    private const double LongScaleBarMm = 1000;
    private const double CrossMm = 4;
    private const double HoleCrossMm = 9;

    // A roll hangs on a wall and is read standing; an office sheet is read at the table.
    private static readonly double[] CodeSizes = [30, 22, 16, 12, 9];

    private readonly SignBuild sign;
    private readonly ShopProfile shop;
    private readonly TemplateSettings settings;
    private readonly IReadOnlyList<SignPiece> pieces;
    private readonly IReadOnlyList<IReadOnlyList<PointD>> holes;
    private readonly IReadOnlyList<double> levels;
    private readonly Bounds letters;
    private readonly TemplateTiling tiling;
    private readonly TextStyle stripTitle;
    private readonly TextStyle stripText;

    public InstallTemplate(SignBuild sign, ShopProfile shop, TemplateSettings settings)
    {
        if (sign.Artwork.Glyphs.Count == 0)
            throw new ArgumentException("Biển chưa có chữ hay hình nào nên chưa in được dưỡng.");
        (this.sign, this.shop, this.settings) = (sign, shop, settings);
        pieces = SignPieces.Of(sign).Placed;
        var drillsHoles = settings.ShowHoles && MountPoints.AreUsed(sign);
        holes = pieces.Select(piece => drillsHoles ? MountPoints.Of(piece, sign.Leds) : []).ToList();
        levels = FindLevels();
        letters = LettersOf(sign);
        tiling = TemplateTiling.For(letters, settings);
        stripTitle = new TextStyle(IsRoll ? 12 : 9, true, Ink.Black);
        stripText = new TextStyle(IsRoll ? 9 : 7.5, false, Ink.Black);
    }

    public static TemplateSize Measure(SignBuild sign, TemplateSettings settings)
    {
        if (sign.Artwork.Glyphs.Count == 0)
            return new TemplateSize(0, 0, 0, 0);
        var tiling = TemplateTiling.For(LettersOf(sign), settings);
        return new TemplateSize(tiling.Columns, tiling.Rows, tiling.SheetWidth, tiling.SheetHeight);
    }

    private bool IsRoll => settings.Paper == TemplatePaper.Roll;
    private string Name => OrderText.SignName(sign.Spec);
    private string LetterSize => OrderText.Size(letters.Width, letters.Height);

    public void Draw(PrintJob job)
    {
        if (!IsRoll)
            DrawGuide(job.AddPage(tiling.SheetWidth, tiling.SheetHeight));
        for (var row = 0; row < tiling.Rows; row++)
        {
            for (var column = 0; column < tiling.Columns; column++)
                DrawSheet(job.AddPage(tiling.SheetWidth, tiling.SheetHeight), column, row);
        }
    }

    private static Bounds LettersOf(SignBuild sign) => sign.Artwork.Glyphs.Select(glyph => Bounds.Of(glyph.Shape))
        .Aggregate((all, one) => all.Include(one));

    /// <summary>
    /// The feet of the letters on each line: the middle one of them, so a tail or a dot below does not count.
    /// </summary>
    private List<double> FindLevels() => pieces.GroupBy(piece => piece.Glyph)
        .Select(glyph => (sign.Artwork.Glyphs[glyph.Key].Line, Body: glyph.MaxBy(piece => piece.Shape.Area)!))
        .Select(glyph => (glyph.Line, Foot: glyph.Body.Shape.MinY))
        .GroupBy(glyph => glyph.Line)
        .Select(line => line.Select(glyph => glyph.Foot).Order().ElementAt(line.Count() / 2))
        .ToList();

    private void DrawSheet(PrintPage page, int column, int row)
    {
        var at = tiling.At(column, row);
        var shown = tiling.Shown(column, row);
        page.Inside(tiling.Window, () =>
        {
            DrawGuides(page, at, shown);
            for (var i = 0; i < pieces.Count; i++)
            {
                if (Touches(Bounds.Of(pieces[i].Shape).Grow(60), shown))
                    DrawPiece(page, at, pieces[i], holes[i]);
            }
        });
        DrawJoins(page, column, row);
        DrawStrip(page, column, row);
    }

    private static bool Touches(Bounds a, Bounds b) =>
        a.MinX <= b.MaxX && a.MaxX >= b.MinX && a.MinY <= b.MaxY && a.MaxY >= b.MinY;

    private void DrawGuides(PrintPage page, Placement at, Bounds shown)
    {
        var style = stripText with { Color = Ink.Muted };
        var (left, right) = (at.PageX(shown.MinX), at.PageX(shown.MaxX));
        foreach (var level in levels)
        {
            var y = at.PageY(level);
            page.Line(left, y, right, y, Ink.Muted, 0.2, 12, 2, 2, 2);
            page.Text("Nét thăng bằng", left + 3, y + 3.5, style);
        }
        var center = at.PageX((letters.MinX + letters.MaxX) / 2);
        page.Line(center, at.PageY(shown.MaxY), center, at.PageY(shown.MinY), Ink.Muted, 0.2, 12, 2, 2, 2);
        page.Text("Giữa biển", center + 1.5, at.PageY(shown.MaxY) + 5, style);
    }

    private static void DrawPiece(PrintPage page, Placement at, SignPiece piece, IReadOnlyList<PointD> holes)
    {
        page.Shape(piece.Shape, at, null, Ink.Black, 0.35);
        foreach (var hole in holes)
        {
            var (x, y) = (at.PageX(hole.x), at.PageY(hole.y));
            page.Circle(x, y, MountPoints.HoleMm / 2, null, Ink.Black, 0.25);
            page.Line(x - HoleCrossMm, y, x + HoleCrossMm, y, Ink.Black, 0.18);
            page.Line(x, y - HoleCrossMm, x, y + HoleCrossMm, Ink.Black, 0.18);
        }
        DrawCode(page, at, piece, holes);
    }

    /// <summary>Inside the piece, as large as fits clear of its holes, else just to its right.</summary>
    private static void DrawCode(PrintPage page, Placement at, SignPiece piece, IReadOnlyList<PointD> holes)
    {
        if (piece.Code.Length == 0)
            return;
        var text = piece.IsWhole ? piece.Code : $"{piece.Code} {piece.Name}";
        foreach (var points in CodeSizes)
        {
            var style = new TextStyle(points, true, Ink.Black);
            if (InnerSpot.ForText(piece.Shape, PrintText.Width(text, style), style.CapitalMm, holes) is not { } spot)
                continue;
            page.TextAt(text, at.PageX(spot.x), at.PageY(spot.y), style, TextAnchor.Center);
            return;
        }
        page.TextAt(text, at.PageX(piece.Shape.MaxX) + 2, at.PageY(piece.Shape.MaxY) + 3,
            new TextStyle(CodeSizes[^1], true, Ink.Black));
    }

    /// <summary>Crosses printed on both sheets where they overlap, and the edge to cut off before taping.</summary>
    private void DrawJoins(PrintPage page, int column, int row)
    {
        var window = tiling.Window;
        var half = tiling.Overlap / 2;
        double[] across = [window.X + 0.2 * window.Width, window.X + 0.8 * window.Width];
        double[] down = [window.Y + 0.2 * window.Height, window.Y + 0.8 * window.Height];
        if (column > 0)
            DrawCrosses(page, [window.X + half], down);
        if (row > 0)
            DrawCrosses(page, across, [window.Y + half]);
        if (column < tiling.Columns - 1)
        {
            DrawCrosses(page, [window.Right - half], down);
            page.Line(window.Right, window.Y, window.Right, window.Bottom, Ink.Black, 0.2, 3, 2);
        }
        if (row < tiling.Rows - 1)
        {
            DrawCrosses(page, across, [window.Bottom - half]);
            page.Line(window.X, window.Bottom, window.Right, window.Bottom, Ink.Black, 0.2, 3, 2);
        }
        if (tiling.Count > 1)
            DrawSheetNumber(page, window.X + 6, window.Y + 6, NumberOf(column, row));
    }

    private static void DrawCrosses(PrintPage page, double[] xs, double[] ys)
    {
        foreach (var (x, y) in xs.SelectMany(x => ys.Select(y => (x, y))))
        {
            page.Line(x - CrossMm, y, x + CrossMm, y, Ink.Black, 0.2);
            page.Line(x, y - CrossMm, x, y + CrossMm, Ink.Black, 0.2);
        }
    }

    private static void DrawSheetNumber(PrintPage page, double x, double y, int number)
    {
        page.Circle(x, y, 3.6, Ink.White, Ink.Black, 0.3);
        page.TextAt($"{number}", x, y, new TextStyle(9, true, Ink.Black), TextAnchor.Center);
    }

    private int NumberOf(int column, int row) => row * tiling.Columns + column + 1;

    private void DrawStrip(PrintPage page, int column, int row)
    {
        var strip = tiling.Strip;
        var bar = IsRoll && strip.Width >= LongScaleBarMm + 400 ? LongScaleBarMm : ScaleBarMm;
        DrawScaleBar(page, strip.X + 1, strip.Y + 4.5, bar);
        var left = strip.X + bar + 6;
        var right = strip.Right;
        if (IsRoll && tiling.Count > 1)
        {
            right -= 60;
            DrawPlan(page, new Box(right + 4, strip.Y + 1.5, 56, strip.Height - 2), NumberOf(column, row));
        }
        var title = tiling.Count == 1
            ? OrderText.Joined("Dưỡng lắp 1:1", Name)
            : OrderText.Joined($"Tờ {NumberOf(column, row)}/{tiling.Count}", Name);
        page.Text(PrintText.Fit(title, stripTitle, right - left), left, strip.Y + 5, stripTitle);
        if (IsRoll)
            DrawRollNotes(page, strip, left, right - left);
        else
            page.Text(PrintText.Fit($"Hàng {row + 1}, cột {column + 1}. Chữ {LetterSize}", stripText, right - left),
                left, strip.Y + 9.5, stripText);
    }

    private void DrawRollNotes(PrintPage page, Box strip, double left, double width)
    {
        var notes = new List<string> { OrderText.Joined($"Chữ {LetterSize}", HoleNote(), PanelNote(), shop.Name) };
        if (tiling.Count > 1)
            notes.Add(JoinNote);
        notes.Add(LevelNote);
        var y = strip.Y + 9.5;
        foreach (var line in notes.SelectMany(note => PrintText.Wrap(note, stripText, width)).Take(4))
        {
            page.Text(line, left, y, stripText);
            y += stripText.LineMm;
        }
    }

    private const string JoinNote =
        "Cắt mép phải và mép dưới theo nét đứt, dán chồng lên tờ kế cho trùng các dấu cộng.";

    private const string LevelNote =
        "Căn nét thăng bằng bằng thước thủy rồi mới khoan. Gắn mỗi mảnh đúng chỗ có mã của nó.";

    private string HoleNote()
    {
        if (!settings.ShowHoles)
            return "";
        if (!MountPoints.AreUsed(sign))
            return "Dán theo nét bao, không có lỗ khoan";
        var without = holes.Count(list => list.Count == 0);
        var count = $"{holes.Sum(list => list.Count)} lỗ bắt gợi ý: khoan đáy chữ và tường cùng một tâm";
        return without == 0 ? count : $"{count}; {without} mảnh hẹp không có lỗ, dán keo";
    }

    private string PanelNote()
    {
        if (SignPicture.PanelOf(sign) is not { } panel)
            return "";
        var (left, bottom) = (letters.MinX - panel.MinX, letters.MinY - panel.MinY);
        return $"Chữ cách mép trái tấm nền {PriceText.Number(left, 1)} mm, mép dưới {PriceText.Number(bottom, 1)} mm";
    }

    private void DrawScaleBar(PrintPage page, double x, double y, double length)
    {
        page.Line(x, y, x + length, y, Ink.Black, 0.3);
        for (var mark = 0.0; mark <= length + 0.01; mark += length / 10)
        {
            var tall = mark < 0.01 || mark > length - 0.01 ? 2.5 : 1.2;
            page.Line(x + mark, y - tall, x + mark, y + tall, Ink.Black, 0.2);
        }
        page.Text($"Đo đúng {PriceText.Number(length)} mm mới dán", x, y + 6.3, stripText with { Bold = true });
    }

    /// <summary>The sheets side by side over the sign, with one of them marked.</summary>
    private void DrawPlan(PrintPage page, Box box, int marked = 0)
    {
        var last = tiling.Shown(tiling.Columns - 1, tiling.Rows - 1);
        var at = Placement.Fit(tiling.Shown(0, 0).Include(last), box);
        for (var number = 1; number <= tiling.Count; number++)
        {
            var shown = tiling.Shown((number - 1) % tiling.Columns, (number - 1) / tiling.Columns);
            var area = new Box(at.PageX(shown.MinX), at.PageY(shown.MaxY), shown.Width * at.Scale,
                shown.Height * at.Scale);
            page.Rectangle(area, number == marked ? Ink.Rule : null, Ink.Muted, 0.15);
        }
        foreach (var piece in pieces)
            page.Shape(piece.Shape, at, null, Ink.Black, 0.2);
        for (var number = 1; number <= tiling.Count; number++)
        {
            var shown = tiling.Shown((number - 1) % tiling.Columns, (number - 1) / tiling.Columns);
            var size = Math.Clamp(Math.Min(shown.Width, shown.Height) * at.Scale * 0.9, 5, 11);
            page.TextAt($"{number}", at.PageX((shown.MinX + shown.MaxX) / 2), at.PageY((shown.MinY + shown.MaxY) / 2),
                new TextStyle(size, true, Ink.Accent), TextAnchor.Center);
        }
    }

    /// <summary>The first page of a template on office paper.</summary>
    private void DrawGuide(PrintPage page)
    {
        const double side = 15;
        var width = page.Width - 2 * side;
        var y = page.Paragraph("DƯỠNG LẮP 1:1", side, side, width, new TextStyle(17, true, Ink.Accent));
        y = page.Paragraph(OrderText.Joined(Name, shop.Name), side, y, width, TextStyle.Strong);
        y = page.Paragraph(OrderText.Joined($"Chữ {LetterSize}", PanelNote()), side, y, width, TextStyle.Body);
        y += 2;
        var step = 1;
        foreach (var text in Steps())
            y = page.Paragraph($"{step++}. {text}", side, y, width, TextStyle.Body) + 0.5;
        var (columns, rows) = (tiling.Columns * tiling.WindowWidth, tiling.Rows * tiling.WindowHeight);
        var height = Math.Min(page.Height - side - y - 6, width * rows / columns);
        DrawPlan(page, new Box(side, y + 6, width, height));
    }

    private IEnumerable<string> Steps()
    {
        yield return $"In {tiling.Count} tờ {settings.Paper} đúng 100% (Actual size), không chọn vừa khổ giấy.";
        yield return "Đo vạch 100 mm trên từng tờ. Sai thì in lại, không dán.";
        if (tiling.Count > 1)
            yield return $"{JoinNote} Số tờ xem hình dưới.";
        yield return $"Ghép xong đo lại bề ngang chữ: phải đúng {PriceText.Number(letters.Width, 1)} mm.";
        yield return LevelNote;
        if (HoleNote() is { Length: > 0 } note)
            yield return $"{note}.";
    }
}
