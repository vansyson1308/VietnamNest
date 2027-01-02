using Clipper2Lib;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Cutting;

/// <summary>
/// The outline a piece is laid out with. Lettering has hundreds of points, and laying out is slow in
/// their number, so a dense piece is replaced by a slightly larger one with few points: it holds the
/// whole piece and reaches at most <see cref="MaxGrowth"/> past it, holes included. A floral logo stays dense
/// even so, and gets a coarser outline that reaches <see cref="CoarseGrowth"/>.
/// </summary>
internal static class NestOutline
{
    /// <summary>Most an outline may stand out from the true piece.</summary>
    public const double MaxGrowth = 0.1;

    /// <summary>Most a coarse outline may.</summary>
    public const double CoarseGrowth = 0.4;

    // As shares of the growth. A chord over a bulge starts well outside the piece and comes near it in the
    // middle; a chord over a hollow starts near and stands out in the middle. Offsets fall short by
    // Region.ArcTolerance at most.
    private const double FarStart = 0.95;
    private const double NearStart = 0.15;
    private const double Reach = 0.84;
    private const double Slack = 0.04;
    private const int DensePointCount = 40;

    // Past this the search no longer keeps to its time.
    private const int MostPoints = 150;

    // A panel with a whole line of letters cut out of it would take minutes to fill hole by hole.
    private const int MostHoles = 4;

    /// <param name="shape">The piece at its true size.</param>
    /// <param name="smallestPiece">
    /// Holes with less area than this take no other piece and are filled, as are all but the largest few.
    /// </param>
    public static Region For(Region shape, double smallestPiece)
    {
        var outline = PointCount(shape) > DensePointCount ? Thin(shape, MaxGrowth) : shape;
        if (PointCount(outline) > MostPoints)
            outline = Thin(shape, CoarseGrowth);
        var holes = outline.Paths.Where(path => Clipper.Area(path) < 0 && -Clipper.Area(path) >= smallestPiece)
            .OrderBy(Clipper.Area).Take(MostHoles);
        var paths = new PathsD(outline.Paths.Where(path => Clipper.Area(path) > 0).Concat(holes));
        return paths.Count(path => Clipper.Area(path) > 0) > 1 ? Hull(paths) : Region.From(paths);
    }

    /// <summary>An offcut's outline with few points, never reaching past the true one.</summary>
    public static Region Inside(Region shape)
    {
        if (PointCount(shape) <= DensePointCount)
            return shape;
        // What lies outside the offcut is thinned like a piece, and what is left is the offcut.
        var around = Region.Rectangle(shape.MinX - 10, shape.MinY - 10, shape.Width + 20, shape.Height + 20);
        return around.Subtract(Thin(around.Subtract(shape), MaxGrowth));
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

    private static int PointCount(Region shape) => shape.Paths.Sum(path => path.Count);

    private static Region Thin(Region shape, double growth)
    {
        var (far, near) = (shape.Offset(FarStart * growth), shape.Offset(NearStart * growth));
        var (reach, slack) = (Reach * growth, Slack * growth);
        var choices = new[]
        {
            far.Paths.Select(path => Chords(path, inward: reach, outward: slack)).ToList(),
            near.Paths.Select(path => Chords(path, inward: slack, outward: reach)).ToList(),
        };
        var thin = Region.From(new PathsD(Fewest(path => Clipper.Area(path) > 0)
            .Concat(Fewest(path => Clipper.Area(path) < 0))));
        return shape.Subtract(thin).Area < 0.01 ? thin : shape;

        IEnumerable<PathD> Fewest(Func<PathD, bool> kind) =>
            choices.Select(paths => paths.Where(kind).ToList()).MinBy(paths => paths.Sum(path => path.Count))!;
    }

    /// <summary>
    /// The longest chords along a closed path with the piece on its left, each at most this far inside
    /// (toward the piece) and outside of the points it passes.
    /// </summary>
    private static PathD Chords(PathD path, double inward, double outward)
    {
        var chords = new PathD();
        for (var at = 0; at < path.Count;)
        {
            chords.Add(path[at]);
            var next = at + 1;
            while (next < path.Count && Passes(at, next + 1))
                next++;
            at = next;
        }
        return chords;

        bool Passes(int from, int to)
        {
            var (a, b) = (path[from], path[to % path.Count]);
            for (var i = from + 1; i < to; i++)
            {
                var limit = Segments.Cross(a, b, path[i]) < 0 ? inward : outward;
                if (Segments.PointDistance(path[i], a, b) > limit)
                    return false;
            }
            return true;
        }
    }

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
