using Clipper2Lib;

namespace VietnamNest.Shop.Importing;

/// <summary>
/// Turns curves into chords that stay within a distance of them. Small curves get finer chords than
/// the distance asks for, or a 3 mm hole would lose a whole percent of its area.
/// </summary>
internal sealed class CurveFlattener(double chord)
{
    private const double FinestShare = 0.002;
    private const int MostSteps = 4096;
    private const int MostHalvings = 10;

    /// <summary>
    /// Adds center + u·cos t + v·sin t for t from start to end. A first point equal to the path's
    /// last is left out.
    /// </summary>
    public void Ellipse(PathD path, PointD center, PointD u, PointD v, double start, double end)
    {
        var steps = Steps(LongerAxis(u, v), Math.Abs(end - start));
        for (var i = 0; i <= steps; i++)
        {
            var (sin, cos) = Math.SinCos(start + (end - start) * i / steps);
            Add(path, center.Plus(u.Times(cos)).Plus(v.Times(sin)));
        }
    }

    /// <summary>A whole ellipse as a closed path, its first point not repeated.</summary>
    public PathD Ring(PointD center, PointD u, PointD v)
    {
        var path = new PathD();
        Ellipse(path, center, u, v, 0, Math.Tau);
        if (path.Count > 1)
            path.RemoveAt(path.Count - 1);
        return path;
    }

    /// <summary>A polyline side with a bulge: the tangent of a quarter of its arc, positive to the left.</summary>
    public void Bulge(PathD path, PointD from, PointD to, double bulge, Affine place)
    {
        var chordLength = Geo.Distance(from, to);
        if (Math.Abs(bulge) < 1e-9 || chordLength == 0)
        {
            Add(path, place.Apply(from));
            Add(path, place.Apply(to));
            return;
        }

        var sweep = 4 * Math.Atan(bulge);
        var away = (1 - bulge * bulge) / (4 * bulge);
        var side = to.Minus(from);
        var center = new PointD((from.x + to.x) / 2 - side.y * away, (from.y + to.y) / 2 + side.x * away);
        var radius = Geo.Distance(center, from);
        var start = Math.Atan2(from.y - center.y, from.x - center.x);
        Add(path, place.Apply(from));
        Ellipse(path, place.Apply(center), place.Direct(radius, 0), place.Direct(0, radius), start, start + sweep);
        path[^1] = place.Apply(to);
    }

    public void Cubic(PathD path, PointD a, PointD b, PointD c, PointD d)
    {
        var bend = Math.Max(a.Minus(b.Times(2)).Plus(c).Length(), b.Minus(c.Times(2)).Plus(d).Length());
        var size = Geo.Distance(a, b) + Geo.Distance(b, c) + Geo.Distance(c, d);
        var allowed = Math.Min(chord, size * FinestShare / 2);
        var steps = allowed <= 0 || bend <= allowed * 1e-3
            ? 1
            : (int)Math.Clamp(Math.Ceiling(Math.Sqrt(0.75 * bend / allowed)), 2, MostSteps);
        Add(path, a);
        for (var i = 1; i < steps; i++)
        {
            var t = (double)i / steps;
            var s = 1 - t;
            Add(path, a.Times(s * s * s).Plus(b.Times(3 * s * s * t)).Plus(c.Times(3 * s * t * t))
                .Plus(d.Times(t * t * t)));
        }
        Add(path, d);
    }

    /// <summary>A B-spline by its control points, knots and, when rational, weights.</summary>
    public void Spline(PathD path, IReadOnlyList<PointD> controls, IReadOnlyList<double> knots,
        IReadOnlyList<double>? weights, int degree)
    {
        var curve = new BSpline(controls, knots, weights, degree);
        for (var i = degree; i < controls.Count; i++)
        {
            var (from, to) = (knots[i], knots[i + 1]);
            if (to <= from)
                continue;
            const int pieces = 4;
            var last = curve.At(from, i);
            Add(path, last);
            for (var piece = 0; piece < pieces; piece++)
            {
                var start = from + (to - from) * piece / pieces;
                var end = from + (to - from) * (piece + 1) / pieces;
                var next = curve.At(end, i);
                Halve(path, curve, i, start, last, end, next, 0);
                last = next;
            }
        }
    }

    /// <summary>A smooth curve through points, for a spline that gives nothing else.</summary>
    public void Through(PathD path, IReadOnlyList<PointD> points, bool closed)
    {
        PointD At(int i) => closed
            ? points[(i % points.Count + points.Count) % points.Count]
            : points[Math.Clamp(i, 0, points.Count - 1)];

        for (var i = 0; i < (closed ? points.Count : points.Count - 1); i++)
        {
            var (from, to) = (At(i), At(i + 1));
            Cubic(path, from, from.Plus(to.Minus(At(i - 1)).Times(1.0 / 6)),
                to.Minus(At(i + 2).Minus(from).Times(1.0 / 6)), to);
        }
    }

    public static void Add(PathD path, PointD point)
    {
        if (path.Count == 0 || path[^1].x != point.x || path[^1].y != point.y)
            path.Add(point);
    }

    private void Halve(PathD path, BSpline curve, int span, double start, PointD first, double end, PointD last,
        int depth)
    {
        var at = (start + end) / 2;
        var middle = curve.At(at, span);
        var allowed = Math.Min(chord, Geo.Distance(first, last) * FinestShare * 8);
        if (depth < MostHalvings && Geo.DistanceToSegment(middle, first, last) > allowed)
        {
            Halve(path, curve, span, start, first, at, middle, depth + 1);
            Halve(path, curve, span, at, middle, end, last, depth + 1);
            return;
        }
        Add(path, last);
    }

    private int Steps(double radius, double sweep)
    {
        if (radius <= 0 || sweep == 0)
            return 1;
        var allowed = Math.Min(chord, radius * FinestShare);
        return (int)Math.Clamp(Math.Ceiling(sweep / (2 * Math.Acos(1 - allowed / radius)) - 1e-9), 1, MostSteps);
    }

    // The longer half axis of an ellipse given by any two conjugate half diameters.
    private static double LongerAxis(PointD u, PointD v)
    {
        var (uu, vv, uv) = (Geo.Dot(u, u), Geo.Dot(v, v), Geo.Dot(u, v));
        return Math.Sqrt((uu + vv) / 2 + Math.Sqrt((uu - vv) * (uu - vv) / 4 + uv * uv));
    }

    private sealed class BSpline(IReadOnlyList<PointD> controls, IReadOnlyList<double> knots,
        IReadOnlyList<double>? weights, int degree)
    {
        private readonly (double X, double Y, double W)[] work = new (double, double, double)[degree + 1];

        // De Boor's algorithm inside the knot span that starts at the given index.
        public PointD At(double t, int span)
        {
            for (var j = 0; j <= degree; j++)
            {
                var index = span - degree + j;
                var weight = weights?[index] ?? 1;
                work[j] = (controls[index].x * weight, controls[index].y * weight, weight);
            }

            for (var level = 1; level <= degree; level++)
            {
                for (var j = degree; j >= level; j--)
                {
                    var low = knots[span - degree + j];
                    var width = knots[span + 1 + j - level] - low;
                    var share = width == 0 ? 0 : (t - low) / width;
                    var (a, b) = (work[j - 1], work[j]);
                    work[j] = (a.X + (b.X - a.X) * share, a.Y + (b.Y - a.Y) * share, a.W + (b.W - a.W) * share);
                }
            }
            var (x, y, w) = work[degree];
            return new PointD(x / w, y / w);
        }
    }
}
