using Clipper2Lib;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Cutting;

/// <summary>
/// The outline a piece is laid out with. Lettering has hundreds of points, and laying out is slow in
/// their number, so a dense piece is replaced by a slightly larger one with few points: it holds the
/// whole piece and reaches at most <see cref="MaxGrowth"/> past it, holes included.
/// </summary>
internal static class NestOutline
{
    /// <summary>Most an outline may stand out from the true piece.</summary>
    public const double MaxGrowth = 0.1;

    // Less than LayoutCheck.Tolerance, which the sheet is widened by, so a piece that just fits still does.
    private const double Growth = 0.045;

    // The round corners of an offset may fall short by Region.ArcTolerance, so a chord this far
    // off the offset still clears the piece.
    private const double ChordTolerance = Growth - Region.ArcTolerance - 0.005;
    private const int DensePointCount = 40;

    /// <param name="shape">The piece at its true size.</param>
    /// <param name="smallestPiece">Holes with less area than this take no other piece and are filled.</param>
    public static Region For(Region shape, double smallestPiece)
    {
        var outline = shape.Paths.Sum(path => path.Count) > DensePointCount ? Thin(shape) : shape;
        var paths = new PathsD(outline.Paths.Where(path => Clipper.Area(path) is > 0 or < 0
            && (Clipper.Area(path) > 0 || -Clipper.Area(path) >= smallestPiece)));
        return paths.Count(path => Clipper.Area(path) > 0) > 1 ? Hull(paths) : Region.From(paths);
    }

    /// <summary>An offcut's outline with few points, never reaching past the true one.</summary>
    public static Region Inside(Region shape)
    {
        if (shape.Paths.Sum(path => path.Count) <= DensePointCount)
            return shape;
        var smaller = Reduce(shape.Offset(-Growth));
        return smaller.Subtract(shape).Area < 0.01 ? smaller : shape.Offset(-Growth);
    }

    /// <summary>A closed path without the points that lie within a distance of the line past them.</summary>
    public static PathD Reduce(PathD path, double tolerance)
    {
        if (path.Count < 4)
            return path;
        var keep = new bool[path.Count + 1];
        var far = Farthest(path, path[0]);
        keep[0] = keep[far] = true;
        Split(0, far);
        Split(far, path.Count);
        return new PathD(path.Where((_, i) => keep[i]));

        void Split(int from, int to)
        {
            var (a, b) = (path[from], path[to % path.Count]);
            var (worst, at) = (tolerance, -1);
            for (var i = from + 1; i < to; i++)
            {
                var distance = Segments.PointDistance(path[i], a, b);
                if (distance > worst)
                    (worst, at) = (distance, i);
            }
            if (at < 0)
                return;
            keep[at] = true;
            Split(from, at);
            Split(at, to);
        }
    }

    private static Region Thin(Region shape)
    {
        var grown = shape.Offset(Growth);
        var thin = Reduce(grown);
        return shape.Subtract(thin).Area < 0.01 ? thin : grown;
    }

    private static Region Reduce(Region shape) =>
        Region.From(new PathsD(shape.Paths.Select(path => Reduce(path, ChordTolerance)).Where(path => path.Count > 2)));

    private static int Farthest(PathD path, PointD from)
    {
        var (best, at) = (-1.0, 1);
        for (var i = 1; i < path.Count; i++)
        {
            var distance = Segments.Distance(path[i], from);
            if (distance > best)
                (best, at) = (distance, i);
        }
        return at;
    }

    /// <summary>One convex outline round pieces that are not joined, so they stay together.</summary>
    private static Region Hull(PathsD paths)
    {
        var points = paths.SelectMany(path => path).OrderBy(p => p.x).ThenBy(p => p.y).ToList();
        var hull = new PathD(HalfHull(points));
        points.Reverse();
        hull.AddRange(HalfHull(points));
        return Region.From([hull]);
    }

    private static List<PointD> HalfHull(List<PointD> points)
    {
        var half = new List<PointD>();
        foreach (var point in points)
        {
            while (half.Count > 1 && Segments.Cross(half[^2], half[^1], point) <= 0)
                half.RemoveAt(half.Count - 1);
            half.Add(point);
        }
        half.RemoveAt(half.Count - 1);
        return half;
    }
}
