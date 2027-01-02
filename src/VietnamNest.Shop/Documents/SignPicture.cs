using Clipper2Lib;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Documents;

/// <summary>Draws one sign small, seen from the front, for quotes and tickets.</summary>
internal sealed class SignPicture
{
    // Room round the picture for its dimensions.
    private const double DimensionRoom = 9;

    // Sides are drawn going away to the lower right, shortened so that the letters stay easy to read.
    private const double DepthShare = 0.45;
    private const double DeepestShare = 0.09;

    private static readonly TextStyle DimensionText = new(7.5, true, Ink.Text);

    private readonly SignBuild sign;
    private readonly Region? panel;
    private readonly Bounds bounds;

    public SignPicture(SignBuild sign)
    {
        this.sign = sign;
        panel = PanelOf(sign);
        Letters = Bounds.Of(sign.Artwork.Outline);
        bounds = panel is null ? Letters : Letters.Include(Bounds.Of(panel));
    }

    /// <summary>The extent of the lettering, in sign coordinates.</summary>
    public Bounds Letters { get; }

    public bool IsEmpty => sign.Artwork.Glyphs.Count == 0;

    /// <summary>The height the picture needs at the full width, up to a limit.</summary>
    public double HeightFor(double width, double mostHeight) => Math.Min(mostHeight,
        (width - 2 * DimensionRoom) * bounds.Height / Math.Max(bounds.Width, 1) + 2 * DimensionRoom);

    /// <summary>How the customer will see it, with its outer size.</summary>
    public void DrawFront(PrintPage page, Box box)
    {
        var at = Placement.Fit(bounds, box.Shrink(DimensionRoom));
        if (panel is not null)
            page.Shape(panel, at, Ink.Tint, Ink.Muted, 0.2);
        var depth = Math.Min(sign.ReturnDepthMm * DepthShare, Letters.Height * DeepestShare);
        if (sign.Spec.Construction.IsPanel)
            depth = 0;
        foreach (var glyph in sign.Artwork.Glyphs)
        {
            if (depth > 0)
                page.Shape(Sides(Coarse(glyph.Shape, at.Scale), depth), at, Ink.Accent);
            page.Shape(glyph.Shape, at, Ink.White, Ink.Accent, 0.25);
        }
        DrawDimensions(page, at, depth);
    }

    /// <summary>
    /// Plain outlines with the code of every loose piece written on it. False when some had no room: a code
    /// across another can be read as neither.
    /// </summary>
    public bool DrawCodes(PrintPage page, Box box, SignPieces pieces)
    {
        var at = Placement.Fit(bounds, box.Shrink(DimensionRoom));
        DrawOutlines(page, at, Ink.Tint);
        var taken = new List<Box>();
        var coded = pieces.Placed.Where(piece => piece.Code.Length > 0).ToList();
        // Letters first: a mark is found by the code of its letter.
        foreach (var piece in coded.OrderByDescending(piece => piece.IsBody))
            DrawCode(page, at, piece, taken);
        DrawDimensions(page, at, 0);
        return taken.Count == coded.Count;
    }

    /// <summary>On a letter, but beside a loose mark: a tone mark is too small to write on.</summary>
    private void DrawCode(PrintPage page, Placement at, SignPiece piece, List<Box> taken)
    {
        var glyph = sign.Artwork.Glyphs[piece.Glyph];
        var style = new TextStyle(Math.Clamp(glyph.HeightMm * at.Scale * 0.6, 4.5, 8), true, Ink.Accent);
        var (x, y) = (at.PageX((piece.Shape.MinX + piece.Shape.MaxX) / 2), at.PageY(piece.Shape.MaxY) - 1.5);
        if (piece.IsBody)
        {
            var spot = InnerSpot.Of(piece.Shape);
            (x, y) = (at.PageX(spot.X), at.PageY(spot.Y));
        }
        else if (piece.Shape.MinY + piece.Shape.MaxY < glyph.Shape.MinY + glyph.Shape.MaxY)
        {
            y = at.PageY(piece.Shape.MinY) + 1.5;
        }
        var width = PrintText.Width(piece.Code, style);
        var height = style.CapitalMm + 0.8;
        var box = new Box(x - width / 2 - 0.4, y - height / 2, width + 0.8, height);
        if (taken.Exists(other => Overlap(box, other)))
            return;
        taken.Add(box);
        if (piece.IsBody)
            page.Rectangle(box, Ink.White);
        page.TextAt(piece.Code, x, y, style, TextAnchor.Center);
    }

    private static bool Overlap(Box a, Box b) => a.X < b.X + b.Width && b.X < a.X + a.Width
        && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;

    /// <summary>Every module at its true size, joined in the order they are wired.</summary>
    public void DrawLeds(PrintPage page, Box box, LedLayout leds, LedModule? module)
    {
        var at = Placement.Fit(bounds, box.Shrink(3));
        DrawOutlines(page, at, null);
        var size = (Length: module?.LengthMm ?? 75, Width: module?.WidthMm ?? 12);
        foreach (var run in leds.Positions.GroupBy(position => position.Run))
        {
            page.Polyline(run.Select(led => (at.PageX(led.X), at.PageY(led.Y))), Ink.Muted, 0.15);
            foreach (var led in run)
                page.Shape(ModuleShape(led, size.Length, size.Width), at, run.Key % 2 == 1 ? Ink.Accent : Ink.Alert);
        }
        foreach (var run in leds.Positions.GroupBy(position => position.Run))
            DrawRunNumber(page, at, run.First());
    }

    /// <summary>The panel behind or around the letters, in sign coordinates; null without one.</summary>
    public static Region? PanelOf(SignBuild sign)
    {
        if (sign.Artwork.Glyphs.Count == 0)
            return null;
        var spec = sign.Spec.Panel;
        if (spec is null && sign.Spec.Construction.IsPanel)
            spec = BackgroundPanel.UsualFor(sign.Artwork, sign.Artwork.Glyphs.Max(glyph => glyph.HeightMm), "");
        return spec is null ? null : BackgroundPanel.Around(sign.Artwork, spec.WidthMm, spec.HeightMm);
    }

    private void DrawOutlines(PrintPage page, Placement at, PdfSharp.Drawing.XColor? fill)
    {
        if (panel is not null)
            page.Shape(panel, at, null, Ink.Rule);
        foreach (var glyph in sign.Artwork.Glyphs)
            page.Shape(glyph.Shape, at, fill, Ink.Text, 0.2);
    }

    private static void DrawRunNumber(PrintPage page, Placement at, LedPosition first)
    {
        var (x, y) = (at.PageX(first.X), at.PageY(first.Y));
        page.Circle(x, y, 1.7, Ink.White, Ink.Text, 0.2);
        page.TextAt($"{first.Run}", x, y, new TextStyle(6, true, Ink.Text), TextAnchor.Center);
    }

    private static Region ModuleShape(LedPosition led, double length, double width) =>
        Region.Rectangle(-length / 2, -width / 2, length, width).Rotate(led.Radians).Move(led.X, led.Y);

    private void DrawDimensions(PrintPage page, Placement at, double depth)
    {
        var (left, right) = (at.PageX(Letters.MinX), at.PageX(Letters.MaxX));
        var (top, bottom) = (at.PageY(Letters.MaxY), at.PageY(Letters.MinY));
        var lowest = at.PageY(bounds.MinY - depth);
        Across(page, left, right, bottom, lowest + 4.5, Letters.Width);
        Upright(page, top, bottom, left, at.PageX(bounds.MinX) - 4.5, Letters.Height);
        if (panel is null)
            return;
        // Letters may reach past their panel, which is then not as wide as the picture.
        var own = Bounds.Of(panel);
        Across(page, at.PageX(own.MinX), at.PageX(own.MaxX), at.PageY(own.MaxY), at.PageY(bounds.MaxY) - 4,
            own.Width);
        Upright(page, at.PageY(own.MaxY), at.PageY(own.MinY), at.PageX(own.MaxX), at.PageX(bounds.MaxX) + 4.5,
            own.Height);
    }

    private static void Across(PrintPage page, double left, double right, double from, double y, double size)
    {
        var away = Math.Sign(y - from);
        page.Line(left, from + 0.8 * away, left, y + away, Ink.Muted, 0.12);
        page.Line(right, from + 0.8 * away, right, y + away, Ink.Muted, 0.12);
        page.Line(left, y, right, y, Ink.Muted, 0.15);
        Tick(page, left, y);
        Tick(page, right, y);
        WriteSize(page, (left + right) / 2, y, size);
    }

    private static void Upright(PrintPage page, double top, double bottom, double from, double x, double size)
    {
        var away = Math.Sign(x - from);
        page.Line(from + 0.8 * away, top, x + away, top, Ink.Muted, 0.12);
        page.Line(from + 0.8 * away, bottom, x + away, bottom, Ink.Muted, 0.12);
        page.Line(x, top, x, bottom, Ink.Muted, 0.15);
        Tick(page, x, top);
        Tick(page, x, bottom);
        WriteSize(page, x, (top + bottom) / 2, size);
    }

    private static void Tick(PrintPage page, double x, double y) =>
        page.Line(x - 0.7, y + 0.7, x + 0.7, y - 0.7, Ink.Text, 0.25);

    private static void WriteSize(PrintPage page, double x, double y, double size)
    {
        var text = PriceText.Number(size, 0);
        var width = PrintText.Width(text, DimensionText);
        page.Rectangle(new Box(x - width / 2 - 0.6, y - 1.6, width + 1.2, 3.2), Ink.White);
        page.TextAt(text, x, y, DimensionText, TextAnchor.Center);
    }

    private static Region Coarse(Region shape, double scale) =>
        Region.From(Clipper.RamerDouglasPeucker(shape.Paths, 0.03 / scale));

    /// <summary>What the outline sweeps over when pushed back by the depth of the sides.</summary>
    private static Region Sides(Region shape, double depth)
    {
        var (dx, dy) = (depth * 0.8, -depth * 0.6);
        var swept = new PathsD();
        foreach (var path in shape.Paths)
        {
            for (var i = 0; i < path.Count; i++)
            {
                var (a, b) = (path[i], path[(i + 1) % path.Count]);
                var side = new PathD { a, b, new(b.x + dx, b.y + dy), new(a.x + dx, a.y + dy) };
                if (Clipper.Area(side) < 0)
                    side.Reverse();
                swept.Add(side);
            }
        }
        return Region.From(swept).Union(shape).Union(shape.Move(dx, dy));
    }
}
