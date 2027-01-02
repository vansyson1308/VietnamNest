using Clipper2Lib;

namespace VietnamNest.Shop.Cutting;

/// <summary>Distances between points and straight edges, in millimeters.</summary>
internal static class Segments
{
    public static double Distance(PointD a, PointD b) =>
        Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y));

    /// <summary>Positive when c lies left of the line from a to b.</summary>
    public static double Cross(PointD a, PointD b, PointD c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

    public static PointD Between(PointD a, PointD b, double share) =>
        new(a.x + (b.x - a.x) * share, a.y + (b.y - a.y) * share);

    public static double PointDistance(PointD p, PointD a, PointD b)
    {
        var (dx, dy) = (b.x - a.x, b.y - a.y);
        var square = dx * dx + dy * dy;
        if (square == 0)
            return Distance(p, a);
        var along = Math.Clamp(((p.x - a.x) * dx + (p.y - a.y) * dy) / square, 0, 1);
        return Distance(p, new PointD(a.x + along * dx, a.y + along * dy));
    }

    public static double EdgeDistance(PointD a, PointD b, PointD c, PointD d)
    {
        if (Cross(a, b, c) * Cross(a, b, d) < 0 && Cross(c, d, a) * Cross(c, d, b) < 0)
            return 0;
        return Math.Min(Math.Min(PointDistance(a, c, d), PointDistance(b, c, d)),
            Math.Min(PointDistance(c, a, b), PointDistance(d, a, b)));
    }
}
