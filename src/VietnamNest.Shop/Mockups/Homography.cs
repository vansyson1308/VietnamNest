namespace VietnamNest.Shop.Mockups;

/// <summary>A place on a picture in pixels, from its upper left corner, Y down.</summary>
public readonly record struct PixelPoint(double X, double Y)
{
    public double DistanceTo(PixelPoint other) => Math.Sqrt(Math.Pow(X - other.X, 2) + Math.Pow(Y - other.Y, 2));

    internal PixelPoint Times(double factor) => new(X * factor, Y * factor);
}

/// <summary>A triple of numbers: a column of a matrix, or a point with its weight.</summary>
internal readonly record struct Triple(double X, double Y, double Z)
{
    public double Length => Math.Sqrt(Dot(this));
    public double Dot(Triple other) => X * other.X + Y * other.Y + Z * other.Z;

    public Triple Cross(Triple other) =>
        new(Y * other.Z - Z * other.Y, Z * other.X - X * other.Z, X * other.Y - Y * other.X);

    public static Triple operator *(Triple a, double factor) => new(a.X * factor, a.Y * factor, a.Z * factor);
    public static Triple operator +(Triple a, Triple b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
}

/// <summary>A 3 by 3 matrix by columns. As a homography it takes points of one flat surface to another.</summary>
internal readonly record struct Homography(Triple A, Triple B, Triple C)
{
    public double Determinant => A.Dot(B.Cross(C));

    /// <summary>
    /// Takes the square from (0, 0) to (1, 1) onto four corners: those of (0, 0), (1, 0), (1, 1) and (0, 1).
    /// </summary>
    public static Homography FromUnitSquare(PixelPoint p00, PixelPoint p10, PixelPoint p11, PixelPoint p01)
    {
        var (dx1, dy1) = (p10.X - p11.X, p10.Y - p11.Y);
        var (dx2, dy2) = (p01.X - p11.X, p01.Y - p11.Y);
        var (sx, sy) = (p00.X - p10.X + p11.X - p01.X, p00.Y - p10.Y + p11.Y - p01.Y);
        var divisor = dx1 * dy2 - dx2 * dy1;
        var g = (sx * dy2 - dx2 * sy) / divisor;
        var h = (dx1 * sy - sx * dy1) / divisor;
        return new Homography(new Triple(p10.X - p00.X + g * p10.X, p10.Y - p00.Y + g * p10.Y, g),
            new Triple(p01.X - p00.X + h * p01.X, p01.Y - p00.Y + h * p01.Y, h), new Triple(p00.X, p00.Y, 1));
    }

    public Triple Times(Triple v) => A * v.X + B * v.Y + C * v.Z;

    public PixelPoint Map(double x, double y)
    {
        var mapped = Times(new Triple(x, y, 1));
        return new PixelPoint(mapped.X / mapped.Z, mapped.Y / mapped.Z);
    }

    public Homography Inverse()
    {
        var scale = 1 / Determinant;
        var (r1, r2, r3) = (B.Cross(C) * scale, C.Cross(A) * scale, A.Cross(B) * scale);
        return new Homography(new Triple(r1.X, r2.X, r3.X), new Triple(r1.Y, r2.Y, r3.Y), new Triple(r1.Z, r2.Z, r3.Z));
    }
}
