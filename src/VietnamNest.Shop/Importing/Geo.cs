using Clipper2Lib;

namespace VietnamNest.Shop.Importing;

/// <summary>The few plane vector steps the cleaning needs.</summary>
internal static class Geo
{
    public static PointD Minus(this PointD a, PointD b) => new(a.x - b.x, a.y - b.y);

    public static PointD Plus(this PointD a, PointD b) => new(a.x + b.x, a.y + b.y);

    public static PointD Times(this PointD a, double factor) => new(a.x * factor, a.y * factor);

    public static double Dot(PointD a, PointD b) => a.x * b.x + a.y * b.y;

    public static double Cross(PointD a, PointD b) => a.x * b.y - a.y * b.x;

    public static double Length(this PointD a) => Math.Sqrt(a.x * a.x + a.y * a.y);

    public static double Distance(PointD a, PointD b) => a.Minus(b).Length();

    public static PointD Middle(PointD a, PointD b) => new((a.x + b.x) / 2, (a.y + b.y) / 2);

    public static double PathLength(PathD path, bool closed)
    {
        var length = 0.0;
        for (var i = 1; i < path.Count; i++)
            length += Distance(path[i - 1], path[i]);
        return closed && path.Count > 1 ? length + Distance(path[^1], path[0]) : length;
    }

    /// <summary>The point of segment ab nearest to p.</summary>
    public static PointD Nearest(PointD p, PointD a, PointD b)
    {
        var along = b.Minus(a);
        var squared = Dot(along, along);
        var t = squared == 0 ? 0 : Math.Clamp(Dot(p.Minus(a), along) / squared, 0, 1);
        return a.Plus(along.Times(t));
    }

    public static double DistanceToSegment(PointD p, PointD a, PointD b) => Distance(p, Nearest(p, a, b));

    /// <summary>Where segments ab and cd cross, when they do so away from being parallel.</summary>
    public static PointD? Crossing(PointD a, PointD b, PointD c, PointD d)
    {
        var (first, second) = (b.Minus(a), d.Minus(c));
        var turn = Cross(first, second);
        if (Math.Abs(turn) <= 1e-9 * first.Length() * second.Length())
            return null;
        var t = Cross(c.Minus(a), second) / turn;
        var u = Cross(c.Minus(a), first) / turn;
        return t is >= 0 and <= 1 && u is >= 0 and <= 1 ? a.Plus(first.Times(t)) : null;
    }

    /// <summary>Where the endless lines through ab and cd meet; null when they are nearly parallel.</summary>
    public static PointD? LinesMeet(PointD a, PointD b, PointD c, PointD d)
    {
        var (first, second) = (b.Minus(a), d.Minus(c));
        var turn = Cross(first, second);
        return Math.Abs(turn) < 0.05 * first.Length() * second.Length()
            ? null
            : a.Plus(first.Times(Cross(c.Minus(a), second) / turn));
    }

    public static double SegmentDistance(PointD a, PointD b, PointD c, PointD d)
    {
        if (Crossing(a, b, c, d) != null)
            return 0;
        return Math.Min(
            Math.Min(DistanceToSegment(a, c, d), DistanceToSegment(b, c, d)),
            Math.Min(DistanceToSegment(c, a, b), DistanceToSegment(d, a, b)));
    }

    public static RectD Overlap(RectD a, RectD b) => new(Math.Max(a.left, b.left), Math.Max(a.top, b.top),
        Math.Min(a.right, b.right), Math.Min(a.bottom, b.bottom));

    public static RectD Bounds(IEnumerable<PathD> paths)
    {
        var (left, top, right, bottom) = (double.MaxValue, double.MaxValue, double.MinValue, double.MinValue);
        foreach (var path in paths)
        {
            foreach (var point in path)
            {
                left = Math.Min(left, point.x);
                right = Math.Max(right, point.x);
                top = Math.Min(top, point.y);
                bottom = Math.Max(bottom, point.y);
            }
        }
        return left > right ? new RectD(0, 0, 0, 0) : new RectD(left, top, right, bottom);
    }
}

/// <summary>An affine map: x' = Ax + Cy + E, y' = Bx + Dy + F.</summary>
internal readonly record struct Affine(double A, double B, double C, double D, double E, double F)
{
    public static Affine Identity { get; } = new(1, 0, 0, 1, 0, 0);

    public static Affine Move(double x, double y) => new(1, 0, 0, 1, x, y);

    public static Affine Scale(double x, double y) => new(x, 0, 0, y, 0, 0);

    public static Affine Turn(double radians)
    {
        var (sin, cos) = Math.SinCos(radians);
        return new Affine(cos, sin, -sin, cos, 0, 0);
    }

    /// <summary>How many times larger the map makes things, on the whole.</summary>
    public double Size => Math.Sqrt(Math.Abs(A * D - B * C));

    public PointD Apply(double x, double y) => new(A * x + C * y + E, B * x + D * y + F);

    public PointD Apply(PointD p) => Apply(p.x, p.y);

    /// <summary>Maps a direction, leaving the move out.</summary>
    public PointD Direct(double x, double y) => new(A * x + C * y, B * x + D * y);

    /// <summary>This map done after <paramref name="inner"/>.</summary>
    public Affine After(Affine inner) => new(
        A * inner.A + C * inner.B,
        B * inner.A + D * inner.B,
        A * inner.C + C * inner.D,
        B * inner.C + D * inner.D,
        A * inner.E + C * inner.F + E,
        B * inner.E + D * inner.F + F);
}
