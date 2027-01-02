namespace VietnamNest.Shop.Signs.Strokes;

/// <summary>A turned rectangle: the body of an LED module, or the room a mark needs.</summary>
internal readonly struct OrientedBox
{
    private readonly double cos;
    private readonly double sin;
    private readonly double halfLength;
    private readonly double halfWidth;

    public OrientedBox(double x, double y, double radians, double length, double width)
    {
        (X, Y, Radians) = (x, y, radians);
        (sin, cos) = Math.SinCos(radians);
        (halfLength, halfWidth) = (length / 2, width / 2);
    }

    public double X { get; }
    public double Y { get; }
    public double Radians { get; }

    /// <summary>From the center to a corner.</summary>
    public double Reach => Math.Sqrt(halfLength * halfLength + halfWidth * halfWidth);

    /// <summary>From a point to the long middle line of the box, cut off this far from the center.</summary>
    public double DistanceToAxis(double x, double y, double halfSpan)
    {
        var (along, across) = ((x - X) * cos + (y - Y) * sin, (y - Y) * cos - (x - X) * sin);
        var beyond = Math.Max(0, Math.Abs(along) - halfSpan);
        return Math.Sqrt(beyond * beyond + across * across);
    }

    /// <summary>From a point to the nearest edge of the box; zero inside it.</summary>
    public double DistanceTo(double x, double y)
    {
        var (along, across) = ((x - X) * cos + (y - Y) * sin, (y - Y) * cos - (x - X) * sin);
        return Math.Sqrt(SquaredDistanceToLocal(along, across));
    }

    /// <summary>True when a value read at every corner is at least this much.</summary>
    public bool CornersAreAll(Func<double, double, double> valueAt, double least)
    {
        var (longX, longY) = (halfLength * cos, halfLength * sin);
        var (wideX, wideY) = (-halfWidth * sin, halfWidth * cos);
        return valueAt(X + longX + wideX, Y + longY + wideY) >= least
            && valueAt(X + longX - wideX, Y + longY - wideY) >= least
            && valueAt(X - longX + wideX, Y - longY + wideY) >= least
            && valueAt(X - longX - wideX, Y - longY - wideY) >= least;
    }

    /// <summary>Zero when the edge touches or crosses the box.</summary>
    public double SquaredDistanceTo(in Edge edge)
    {
        var local = ToLocal(edge);
        if (Crosses(local))
            return 0;
        var nearest = Math.Min(SquaredDistanceToLocal(local.Ax, local.Ay), SquaredDistanceToLocal(local.Bx, local.By));
        nearest = Math.Min(nearest, local.SquaredDistanceTo(halfLength, halfWidth));
        nearest = Math.Min(nearest, local.SquaredDistanceTo(-halfLength, halfWidth));
        nearest = Math.Min(nearest, local.SquaredDistanceTo(halfLength, -halfWidth));
        return Math.Min(nearest, local.SquaredDistanceTo(-halfLength, -halfWidth));
    }

    /// <summary>True unless a straight gap this wide fits between the two boxes.</summary>
    public bool IsWithin(in OrientedBox other, double gap)
    {
        var (dx, dy) = (other.X - X, other.Y - Y);
        return !Separates(cos, sin, dx, dy, other, gap)
            && !Separates(-sin, cos, dx, dy, other, gap)
            && !Separates(other.cos, other.sin, dx, dy, other, gap)
            && !Separates(-other.sin, other.cos, dx, dy, other, gap);
    }

    private bool Separates(double axisX, double axisY, double dx, double dy, in OrientedBox other, double gap) =>
        Math.Abs(dx * axisX + dy * axisY) >= Shadow(axisX, axisY) + other.Shadow(axisX, axisY) + gap - 1e-9;

    private double Shadow(double axisX, double axisY) =>
        halfLength * Math.Abs(cos * axisX + sin * axisY) + halfWidth * Math.Abs(cos * axisY - sin * axisX);

    private Edge ToLocal(in Edge edge)
    {
        var (ax, ay, bx, by) = (edge.Ax - X, edge.Ay - Y, edge.Bx - X, edge.By - Y);
        return new Edge(ax * cos + ay * sin, ay * cos - ax * sin, bx * cos + by * sin, by * cos - bx * sin);
    }

    private double SquaredDistanceToLocal(double x, double y)
    {
        var dx = Math.Max(Math.Abs(x) - halfLength, 0);
        var dy = Math.Max(Math.Abs(y) - halfWidth, 0);
        return dx * dx + dy * dy;
    }

    private bool Crosses(in Edge local)
    {
        var (from, to) = (0.0, 1.0);
        var (dx, dy) = (local.Bx - local.Ax, local.By - local.Ay);
        return Clip(-dx, local.Ax + halfLength, ref from, ref to)
            && Clip(dx, halfLength - local.Ax, ref from, ref to)
            && Clip(-dy, local.Ay + halfWidth, ref from, ref to)
            && Clip(dy, halfWidth - local.Ay, ref from, ref to);
    }

    // One side of Liang-Barsky clipping; false when nothing of the edge is left.
    private static bool Clip(double slope, double room, ref double from, ref double to)
    {
        if (slope == 0)
            return room >= 0;
        var at = room / slope;
        if (slope < 0)
            from = Math.Max(from, at);
        else
            to = Math.Min(to, at);
        return from <= to;
    }
}
