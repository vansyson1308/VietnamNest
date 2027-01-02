using Clipper2Lib;

namespace VietnamNest.Shop.Signs.Strokes;

/// <summary>One straight piece of a boundary.</summary>
internal readonly record struct Edge(double Ax, double Ay, double Bx, double By)
{
    public double Length => Math.Sqrt((Bx - Ax) * (Bx - Ax) + (By - Ay) * (By - Ay));

    /// <summary>The point on the edge nearest to (x, y).</summary>
    public (double X, double Y) Nearest(double x, double y)
    {
        var (dx, dy) = (Bx - Ax, By - Ay);
        var squared = dx * dx + dy * dy;
        var share = squared > 0 ? Math.Clamp(((x - Ax) * dx + (y - Ay) * dy) / squared, 0, 1) : 0;
        return (Ax + share * dx, Ay + share * dy);
    }

    public bool Crosses(PointD from, PointD to) =>
        SideOf(from) * SideOf(to) < 0
        && Side(from, to, new PointD(Ax, Ay)) * Side(from, to, new PointD(Bx, By)) <= 0;

    private double SideOf(PointD point) => Side(new PointD(Ax, Ay), new PointD(Bx, By), point);

    private static double Side(PointD from, PointD to, PointD point) =>
        (to.x - from.x) * (point.y - from.y) - (to.y - from.y) * (point.x - from.x);

    public double SquaredDistanceTo(double x, double y)
    {
        var (nearX, nearY) = Nearest(x, y);
        return (nearX - x) * (nearX - x) + (nearY - y) * (nearY - y);
    }
}
