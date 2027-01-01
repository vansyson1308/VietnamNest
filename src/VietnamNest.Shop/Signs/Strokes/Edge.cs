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

    public double SquaredDistanceTo(double x, double y)
    {
        var (nearX, nearY) = Nearest(x, y);
        return (nearX - x) * (nearX - x) + (nearY - y) * (nearY - y);
    }
}
