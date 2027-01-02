using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs;

/// <summary>Cuts a flat part that no sheet holds into pieces to be butted together, along the shortest seams.</summary>
internal static class SheetJoints
{
    // A router keeps this much at every edge. Seams leave a little more, see SheetRoom.
    private const double LeastMargin = 15;

    private const double TurnStep = Math.PI / 36;
    private const double SeamWidth = 0.2;
    private const int SeamsTried = 24;
    private const int MostPieces = 40;

    /// <summary>The part itself when it fits some sheet of its material, or when the material is not known.</summary>
    public static IReadOnlyList<Region> Split(Region part, string materialId, PriceBook prices)
    {
        if (prices.Material(materialId) is not { Sizes.Count: > 0 } material)
            return [part];
        var done = new List<Region>();
        var waiting = new Queue<Region>([part]);
        while (waiting.Count > 0)
        {
            var next = waiting.Dequeue();
            if (Fits(next, material) || done.Count + waiting.Count > MostPieces || Halve(next, material) is not { } cut)
                done.Add(next);
            else
                cut.ForEach(waiting.Enqueue);
        }
        return done.Count < 2 ? done : done.OrderBy(piece => piece.MinX).ThenBy(piece => piece.MinY).ToList();
    }

    /// <summary>
    /// True when brushed sheet has to run up the letters instead of across them: tall letters then fit, and
    /// every letter of the sign shows the same grain.
    /// </summary>
    public static bool RunsUpright(IReadOnlyList<Region> parts, string materialId, PriceBook prices)
    {
        if (prices.Material(materialId) is not { PartsMayTurn: false, Sizes.Count: > 0 } material)
            return false;
        var across = parts.Count(part => !Fits(part, material));
        return across > 0 && parts.Count(part => !Fits(part.Rotate(Math.PI / 2), material)) < across;
    }

    /// <summary>The bits of a mark that lie on a piece: one that crosses a seam goes on each side of it.</summary>
    public static IEnumerable<MarkPath> OnPiece(MarkPath mark, Region piece)
    {
        if (mark.Points.All(point => piece.Contains(point.x, point.y)))
            return [mark];
        if (mark.Closed)
            return [];
        var clipper = new ClipperD(Region.Precision);
        clipper.AddOpenSubject(new PathsD { mark.Points });
        clipper.AddClip(piece.Paths);
        var (closed, open) = (new PathsD(), new PathsD());
        clipper.Execute(ClipType.Intersection, FillRule.NonZero, closed, open);
        return open.Where(path => path.Count > 1).Select(path => new MarkPath(path, false));
    }

    private static bool Fits(Region part, SheetMaterial material)
    {
        var turns = material.PartsMayTurn ? (int)Math.Round(Math.PI / TurnStep) : 1;
        // Turned by its corners alone: nothing else decides how wide it gets.
        var hull = new PathsD { Hull(part) };
        for (var turn = 0; turn < turns; turn++)
        {
            var (sin, cos) = Math.SinCos(turn * TurnStep);
            var bounds = Clipper.GetBounds(new PathD(hull[0].Select(p =>
                new PointD(p.x * cos - p.y * sin, p.x * sin + p.y * cos))));
            if (material.Sizes.Any(size => bounds.Width <= LongSide(size) - 2 * LeastMargin
                && bounds.Height <= ShortSide(size) - 2 * LeastMargin))
                return true;
        }
        return false;
    }

    private static List<Region>? Halve(Region part, SheetMaterial material)
    {
        var largest = material.Sizes.MaxBy(size => size.WidthMm * size.LengthMm)!;
        var (along, across) = (LongSide(largest) - 2 * SheetRoom.MarginMm, ShortSide(largest) - 2 * SheetRoom.MarginMm);
        // A piece may lie on its side only where the material lets it.
        var widest = part.Height <= across || !material.PartsMayTurn ? along : across;
        var tallest = part.Width <= along || !material.PartsMayTurn ? across : along;
        var choices = new List<(int Pieces, double Seam, List<Region> Parts)>();
        if (part.Width > widest)
            choices.AddRange(Seams(part.Width, widest).Select(at => CutAt(part, part.MinX + at, upright: true)));
        if (part.Height > tallest)
            choices.AddRange(Seams(part.Height, tallest).Select(at => CutAt(part, part.MinY + at, upright: false)));
        return choices.Count == 0 ? null : choices.OrderBy(choice => choice.Pieces).ThenBy(choice => choice.Seam)
            .First().Parts;
    }

    /// <summary>Places for a seam that leave the fewest strips, measured from one side.</summary>
    private static IEnumerable<double> Seams(double size, double most)
    {
        var strips = (int)Math.Ceiling(size / most);
        var from = Math.Max(0.1 * most, size - (strips - 1) * most);
        var to = Math.Min(most, size - 0.1 * most);
        return from >= to ? [size / strips] : Enumerable.Range(0, SeamsTried + 1)
            .Select(i => from + (to - from) * i / SeamsTried);
    }

    private static (int, double, List<Region>) CutAt(Region part, double at, bool upright)
    {
        var (x, y, width, height) = (part.MinX - 1, part.MinY - 1, part.Width + 2, part.Height + 2);
        var first = upright ? Region.Rectangle(x, y, at - x, height) : Region.Rectangle(x, y, width, at - y);
        var band = upright ? Region.Rectangle(at, y, SeamWidth, height) : Region.Rectangle(x, at, width, SeamWidth);
        List<Region> parts = [.. part.Intersect(first).Pieces(), .. part.Subtract(first).Pieces()];
        return (parts.Count, part.Intersect(band).Area / SeamWidth, parts);
    }

    private static PathD Hull(Region part)
    {
        var points = part.Paths.SelectMany(path => path).OrderBy(p => p.x).ThenBy(p => p.y).ToList();
        var hull = new List<PointD>();
        foreach (var side in new[] { points, Enumerable.Reverse(points).ToList() })
        {
            var start = hull.Count;
            foreach (var point in side)
            {
                while (hull.Count - start >= 2 && Turn(hull[^2], hull[^1], point) <= 0)
                    hull.RemoveAt(hull.Count - 1);
                hull.Add(point);
            }
            hull.RemoveAt(hull.Count - 1);
        }
        return new PathD(hull);

        static double Turn(PointD a, PointD b, PointD c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
    }

    private static double LongSide(SheetSize size) => Math.Max(size.WidthMm, size.LengthMm);

    private static double ShortSide(SheetSize size) => Math.Min(size.WidthMm, size.LengthMm);
}
