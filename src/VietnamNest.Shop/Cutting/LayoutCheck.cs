using Clipper2Lib;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Cutting;

/// <summary>
/// Measures a finished layout on the true pieces, apart from the code that made it: nothing leaves
/// the sheet, nothing touches, and every gap is as wide as asked.
/// </summary>
public static class LayoutCheck
{
    /// <summary>How far a gap may fall short of the setting.</summary>
    public const double Tolerance = 0.05;

    // Coordinates are kept to 0.0001 mm, so a measured gap is good to a little less than that.
    private const double Rounding = 0.001;

    /// <summary>Indexes of the pieces to take off so that what stays on the sheet is right.</summary>
    public static IReadOnlyList<int> Offenders(CutSheet sheet, double gapMm, double marginMm)
    {
        var shapes = sheet.Parts.Select(part => part.OnSheet()).ToList();
        var offenders = new List<int>();
        for (var i = 0; i < shapes.Count; i++)
        {
            var fits = StaysOn(shapes[i], sheet.Stock, marginMm) && Enumerable.Range(0, i)
                .Where(j => !offenders.Contains(j))
                .All(j => Gap(shapes[i], shapes[j], gapMm) >= gapMm - Tolerance - Rounding);
            if (!fits)
                offenders.Add(i);
        }
        return offenders;
    }

    /// <summary>
    /// Distance between two pieces: zero when they touch or overlap, infinity when it is more than the
    /// limit. A piece inside a hole of the other is measured to the edge of the hole.
    /// </summary>
    public static double Gap(Region a, Region b, double limitMm)
    {
        var distance = EdgeGap(a.Paths, b.Paths, limitMm);
        return distance > 0 && (HoldsPointOf(a, b) || HoldsPointOf(b, a)) ? 0 : distance;
    }

    /// <summary>The narrowest gap on a sheet, or infinity when none is under the limit.</summary>
    public static double SmallestGap(CutSheet sheet, double limitMm)
    {
        var shapes = sheet.Parts.Select(part => part.OnSheet()).ToList();
        return shapes.SelectMany((shape, i) => shapes.Take(i).Select(other => Gap(shape, other, limitMm)))
            .DefaultIfEmpty(double.PositiveInfinity).Min();
    }

    private static bool StaysOn(Region shape, SheetStock stock, double marginMm)
    {
        var margin = marginMm - Tolerance - Rounding;
        var inBox = shape.MinX >= margin && shape.MinY >= margin
            && shape.MaxX <= stock.LengthMm - margin && shape.MaxY <= stock.WidthMm - margin;
        if (!inBox || stock.Outline is not { } outline)
            return inBox;
        return shape.Paths.All(path => outline.Contains(path[0].x, path[0].y))
            && !HoldsPointOf(shape, outline)
            && EdgeGap(shape.Paths, outline.Paths, marginMm) >= margin;
    }

    private static bool HoldsPointOf(Region holder, Region other) =>
        other.Paths.Any(path => holder.Contains(path[0].x, path[0].y));

    private static double EdgeGap(PathsD a, PathsD b, double limit)
    {
        var (boxA, boxB) = (Clipper.GetBounds(a), Clipper.GetBounds(b));
        if (boxA.left > boxB.right + limit || boxB.left > boxA.right + limit
            || boxA.top > boxB.bottom + limit || boxB.top > boxA.bottom + limit)
            return double.PositiveInfinity;
        var near = Edges(b, boxA, limit);
        var best = double.PositiveInfinity;
        foreach (var (p, q) in Edges(a, boxB, limit))
        {
            foreach (var (r, s) in near)
            {
                if (BoxesWithin(p, q, r, s, limit))
                    best = Math.Min(best, Segments.EdgeDistance(p, q, r, s));
            }
        }
        return best > limit ? double.PositiveInfinity : best;
    }

    private static List<(PointD, PointD)> Edges(PathsD paths, RectD near, double limit)
    {
        var edges = new List<(PointD, PointD)>();
        foreach (var path in paths)
        {
            for (var i = 0; i < path.Count; i++)
            {
                var (p, q) = (path[i], path[(i + 1) % path.Count]);
                if (BoxesWithin(p, q, new PointD(near.left, near.top), new PointD(near.right, near.bottom), limit))
                    edges.Add((p, q));
            }
        }
        return edges;
    }

    private static bool BoxesWithin(PointD p, PointD q, PointD r, PointD s, double limit) =>
        Math.Min(p.x, q.x) <= Math.Max(r.x, s.x) + limit && Math.Min(r.x, s.x) <= Math.Max(p.x, q.x) + limit
        && Math.Min(p.y, q.y) <= Math.Max(r.y, s.y) + limit && Math.Min(r.y, s.y) <= Math.Max(p.y, q.y) + limit;
}
