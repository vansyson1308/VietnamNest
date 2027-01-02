using Clipper2Lib;

namespace VietnamNest.Shop.Cutting;

/// <summary>
/// A corner of a fitted path. Bulge describes the way to the next corner as DXF does: zero for a
/// straight line, else the tangent of a quarter of the arc's angle, positive counter-clockwise.
/// </summary>
public readonly record struct FitVertex(double X, double Y, double Bulge);

public readonly record struct FitCircle(double X, double Y, double Radius);

/// <summary>A path of straight lines and arcs, or one whole circle.</summary>
public sealed record FittedPath(IReadOnlyList<FitVertex> Vertices, bool Closed, FitCircle? Circle = null)
{
    /// <summary>Lines, arcs and circles a machine reads for this path.</summary>
    public int SegmentCount => Circle != null ? 1 : Closed ? Vertices.Count : Vertices.Count - 1;

    public FittedPath Place(PlacedPart place)
    {
        var vertices = Vertices.Select(vertex =>
        {
            var at = place.Place(new PointD(vertex.X, vertex.Y));
            return new FitVertex(at.x, at.y, vertex.Bulge);
        }).ToList();
        if (Circle is not { } circle)
            return this with { Vertices = vertices };
        var center = place.Place(new PointD(circle.X, circle.Y));
        return this with { Vertices = vertices, Circle = new FitCircle(center.x, center.y, circle.Radius) };
    }
}

/// <summary>
/// Turns outlines made of many short lines back into the lines, arcs and circles they came from, so a
/// machine gets a smooth path and a worker a small file. The result stays within a tolerance of the
/// outline, and corners stay where they are.
/// </summary>
public static class ArcFitter
{
    public const double DefaultTolerance = 0.02;

    // Controllers read very large radii badly, and the line is as good.
    private const double MaxRadius = 10_000;
    private const int MinCirclePoints = 8;
    private const int MinArcChords = 3;

    // Curves are broken into chords that turn by less than this, in radians.
    private const double SmoothTurn = 0.55;

    public static FittedPath Fit(PathD points, bool closed, double tolerance = DefaultTolerance)
    {
        ArgumentNullException.ThrowIfNull(points);
        var path = Distinct(points, closed);
        if (!closed || path.Count < 3)
            return new FittedPath(FitOpen(path, tolerance), closed);
        if (TryCircle(path, tolerance) is { } circle)
            return new FittedPath(path.Select(p => new FitVertex(p.x, p.y, 0)).ToList(), true, circle);
        var loop = StartAtACorner(path);
        loop.Add(loop[0]);
        var vertices = FitOpen(loop, tolerance);
        vertices.RemoveAt(vertices.Count - 1);
        var flat = vertices.Count < 3 && vertices.All(vertex => vertex.Bulge == 0);
        return new FittedPath(flat ? path.Select(p => new FitVertex(p.x, p.y, 0)).ToList() : vertices, true);
    }

    private static List<PointD> Distinct(PathD points, bool closed)
    {
        var path = new List<PointD>();
        foreach (var point in points)
        {
            if (path.Count == 0 || Segments.Distance(path[^1], point) > 1e-6)
                path.Add(point);
        }
        if (closed && path.Count > 1 && Segments.Distance(path[^1], path[0]) <= 1e-6)
            path.RemoveAt(path.Count - 1);
        return path;
    }

    /// <summary>
    /// Starts a loop where a line or arc must end anyway, so none is split: at its sharpest corner, or on a
    /// smooth loop at the end of its longest line.
    /// </summary>
    private static List<PointD> StartAtACorner(List<PointD> path)
    {
        var start = Enumerable.Range(0, path.Count).MaxBy(TurnAt);
        if (TurnAt(start) < SmoothTurn)
            start = Enumerable.Range(0, path.Count).MaxBy(i => Segments.Distance(path[i], At(i - 1)));
        return path.Skip(start).Concat(path.Take(start)).ToList();

        PointD At(int i) => path[(i + path.Count) % path.Count];
        double TurnAt(int i) => Math.Abs(Turn(At(i - 1), path[i], At(i + 1)));
    }

    /// <summary>The change of direction at b, in radians, positive to the left.</summary>
    private static double Turn(PointD a, PointD b, PointD c)
    {
        var along = (b.x - a.x) * (c.x - b.x) + (b.y - a.y) * (c.y - b.y);
        return Math.Atan2(Segments.Cross(a, b, c), along);
    }

    private static List<FitVertex> FitOpen(List<PointD> path, double tolerance)
    {
        var vertices = new List<FitVertex>();
        var at = 0;
        while (at < path.Count - 1)
        {
            var line = Longest(path, at, to => IsLine(path, at, to, tolerance / 4));
            var bulge = 0.0;
            var arc = Longest(path, at, to => TryArc(path, at, to, tolerance, out _));
            var end = line;
            if (arc > line && arc - at >= MinArcChords && TryArc(path, at, arc, tolerance, out bulge))
                end = arc;
            vertices.Add(new FitVertex(path[at].x, path[at].y, end == line ? 0 : bulge));
            at = end;
        }
        if (path.Count > 0)
            vertices.Add(new FitVertex(path[^1].x, path[^1].y, 0));
        return vertices;
    }

    /// <summary>The farthest end a test accepts, found by growing steps, then shrinking ones.</summary>
    private static int Longest(List<PointD> path, int start, Func<int, bool> accepts)
    {
        var good = start + 1;
        var growing = true;
        for (var step = 1; step > 0;)
        {
            if (good + step < path.Count && accepts(good + step))
            {
                good += step;
                step = growing ? step * 2 : step;
                continue;
            }
            growing = false;
            step /= 2;
        }
        return good;
    }

    private static bool IsLine(List<PointD> path, int start, int end, double tolerance)
    {
        for (var i = start + 1; i < end; i++)
        {
            if (Segments.PointDistance(path[i], path[start], path[end]) > tolerance)
                return false;
        }
        return true;
    }

    /// <summary>An arc of at most half a circle from one point to another that passes all between.</summary>
    private static bool TryArc(List<PointD> path, int start, int end, double tolerance, out double bulge)
    {
        bulge = 0;
        var chord = Segments.Distance(path[start], path[end]);
        if (chord < 1e-3)
            return false;
        // Points of a true arc lie on it. A free curve needs the whole tolerance, so the arc then runs
        // between the points and the middles of the lines.
        return TryAngle(path, start, end, AverageAngle(path, start, end, false), chord, tolerance, out bulge)
            || TryAngle(path, start, end, AverageAngle(path, start, end, true), chord, tolerance, out bulge);
    }

    private static bool TryAngle(List<PointD> path, int start, int end, double angle, double chord, double tolerance,
        out double bulge)
    {
        bulge = 0;
        if (Math.Abs(angle) < 1e-6 || Math.Abs(angle) > Math.PI * 1.0001)
            return false;
        var (a, b) = (path[start], path[end]);
        var radius = chord / (2 * Math.Sin(Math.Min(Math.Abs(angle), Math.PI) / 2));
        if (radius > MaxRadius)
            return false;
        var toCenter = chord / 2 / Math.Tan(angle / 2);
        var center = new PointD((a.x + b.x) / 2 - (b.y - a.y) / chord * toCenter,
            (a.y + b.y) / 2 + (b.x - a.x) / chord * toCenter);
        bulge = Math.Tan(angle / 4);
        return FollowsArc(path, start, end, center, radius, Math.Sign(angle), tolerance);
    }

    /// <summary>
    /// Every point between sees the chord under an angle that gives the arc's; points near the middle
    /// say more about it and weigh more.
    /// </summary>
    private static double AverageAngle(List<PointD> path, int start, int end, bool withMiddles)
    {
        var (a, b) = (path[start], path[end]);
        var (sum, weights) = (0.0, 0.0);
        for (var i = start; i < end; i++)
        {
            if (i > start)
                Weigh(path[i]);
            if (withMiddles)
                Weigh(Segments.Between(path[i], path[i + 1], 0.5));
        }
        return weights == 0 ? 0 : sum / weights;

        void Weigh(PointD point)
        {
            var cross = Segments.Cross(point, a, b);
            var dot = (a.x - point.x) * (b.x - point.x) + (a.y - point.y) * (b.y - point.y);
            var weight = Segments.Distance(point, a) * Segments.Distance(point, b);
            sum += weight * weight * 2 * (Math.PI - Math.Atan2(Math.Abs(cross), dot)) * -Math.Sign(cross);
            weights += weight * weight;
        }
    }

    private static bool FollowsArc(List<PointD> path, int start, int end, PointD center, double radius, int direction,
        double tolerance)
    {
        for (var i = start; i < end; i++)
        {
            var (p, q) = (path[i], path[i + 1]);
            var middle = Segments.Between(p, q, 0.5);
            if (Segments.Cross(center, p, q) * direction <= 0
                || Math.Abs(Segments.Distance(q, center) - radius) > tolerance
                || Math.Abs(Segments.Distance(middle, center) - radius) > tolerance)
                return false;
        }
        return true;
    }

    private static FitCircle? TryCircle(List<PointD> path, double tolerance)
    {
        if (path.Count < MinCirclePoints || FitCenter(path) is not { } center)
            return null;
        var radius = path.Average(point => Segments.Distance(point, center));
        var loop = path.Append(path[0]).ToList();
        var direction = Math.Sign(Segments.Cross(center, loop[0], loop[1]));
        var turned = Enumerable.Range(0, path.Count)
            .Sum(i => Math.Abs(Turn(loop[i], loop[i + 1], loop[(i + 1) % path.Count + 1])));
        return radius <= MaxRadius && turned < 2.5 * Math.PI
            && path.All(point => Math.Abs(Segments.Distance(point, center) - radius) <= tolerance / 2)
            && FollowsArc(loop, 0, path.Count, center, radius, direction, tolerance)
            ? new FitCircle(center.x, center.y, radius)
            : null;
    }

    /// <summary>The center of the least-squares circle through points that may be unevenly spaced.</summary>
    private static PointD? FitCenter(List<PointD> path)
    {
        var (meanX, meanY) = (path.Average(p => p.x), path.Average(p => p.y));
        double xx = 0, xy = 0, yy = 0, xr = 0, yr = 0;
        foreach (var point in path)
        {
            var (x, y) = (point.x - meanX, point.y - meanY);
            var square = x * x + y * y;
            xx += x * x;
            xy += x * y;
            yy += y * y;
            xr += x * square;
            yr += y * square;
        }
        var determinant = xx * yy - xy * xy;
        if (determinant <= 1e-9 * xx * yy)
            return null;
        return new PointD(meanX + (xr * yy - yr * xy) / (2 * determinant),
            meanY + (yr * xx - xr * xy) / (2 * determinant));
    }
}
