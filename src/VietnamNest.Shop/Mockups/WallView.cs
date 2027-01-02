namespace VietnamNest.Shop.Mockups;

/// <summary>
/// The camera that took a photo, seen from the wall: millimeters with X to the right and Y up from the
/// frame's lower left corner, and Z out of the wall toward the street.
/// </summary>
/// <remarks>
/// Four corners give the wall itself exactly. How wide it is for its height, and how things stand out of it,
/// also needs the lens: from the photo's own notes, else from the corners when they run together enough in
/// both directions, else that of a usual phone.
/// </remarks>
public sealed class WallView
{
    /// <summary>The main camera of most phones, as a lens on a 35 mm camera.</summary>
    public const double UsualFocal35Mm = 26;

    private const double Diagonal35Mm = 43.27;

    // Lines must close in by this share over the frame before the lens can be read from them.
    private const double ClearConvergence = 0.06;

    // Nearer to the camera than this, for the distance of the frame's corner, nothing can be drawn.
    private const double NearestShare = 0.05;

    private readonly Homography wall;
    private readonly Homography toWall;
    private readonly Triple outward;
    private readonly Triple eye;

    private WallView(Homography wall, Triple outward, double widthMm, double heightMm, bool isToScale)
    {
        (this.wall, this.outward, WidthMm, HeightMm, IsToScale) = (wall, outward, widthMm, heightMm, isToScale);
        toWall = wall.Inverse();
        var lens = new Homography(wall.A, wall.B, outward).Inverse();
        eye = lens.Times(wall.C) * -1;
        Lens = lens;
    }

    /// <summary>The frame's true size.</summary>
    public double WidthMm { get; }
    public double HeightMm { get; }

    /// <summary>False while no true length is known, and the size is only assumed.</summary>
    public bool IsToScale { get; }

    /// <summary>Where the camera was.</summary>
    internal Triple Eye => eye;

    /// <summary>Takes a pixel, with 1 as its third number, to the direction the camera looked in there.</summary>
    internal Homography Lens { get; }

    /// <summary>
    /// Works the camera out, or null when the corners make no wall.
    /// </summary>
    /// <param name="assumedWidthMm">The frame's width while no true length is known.</param>
    public static WallView? Find(SignMockup mockup, double assumedWidthMm)
    {
        var frame = mockup.Frame;
        if (!frame.IsUsable || assumedWidthMm <= 0)
            return null;
        var (middleX, middleY) = (mockup.PhotoWidth / 2.0, mockup.PhotoHeight / 2.0);
        var centered = frame.Map(p => new PixelPoint(p.X - middleX, p.Y - middleY));
        var square = Homography.FromUnitSquare(centered.BottomLeft, centered.BottomRight, centered.TopRight,
            centered.TopLeft);
        var focal = FocalOf(mockup, square);
        var (across, up) = (Unproject(square.A, focal), Unproject(square.B, focal));
        var aspect = mockup.FrameAspect ?? across.Length / up.Length;
        var height = HeightFor(mockup, aspect, assumedWidthMm);
        if (!double.IsFinite(height) || height <= 0)
            return null;
        var width = aspect * height;
        var (x, y) = (across * (1 / width), up * (1 / height));
        // One millimeter out of the wall is as long as one along it.
        var outward = x.Cross(y);
        outward *= Math.Sqrt(x.Length * y.Length) / outward.Length;
        var origin = Unproject(square.C, focal);
        return new WallView(new Homography(Place(x), Place(y), Place(origin)), Place(outward), width, height,
            mockup.Ruler.LengthMm is not null);

        Triple Place(Triple direction) => new(focal * direction.X + middleX * direction.Z,
            focal * direction.Y + middleY * direction.Z, direction.Z);
    }

    /// <summary>The same view of the photo at another size.</summary>
    internal WallView Scaled(double factor)
    {
        return new WallView(new Homography(Shrink(wall.A), Shrink(wall.B), Shrink(wall.C)), Shrink(outward),
            WidthMm, HeightMm, IsToScale);

        Triple Shrink(Triple column) => new(column.X * factor, column.Y * factor, column.Z);
    }

    /// <summary>Where a point on the wall, or this far out of it, is on the photo.</summary>
    public PixelPoint Project(double x, double y, double z = 0)
    {
        var at = wall.A * x + wall.B * y + wall.C + outward * z;
        return new PixelPoint(at.X / at.Z, at.Y / at.Z);
    }

    /// <summary>False for a point level with the camera or behind it, which no photo shows.</summary>
    public bool IsAhead(double x, double y, double z = 0) =>
        (wall.A * x + wall.B * y + wall.C + outward * z).Z > NearestShare * wall.C.Z;

    /// <summary>The point of the wall seen at a pixel, in millimeters.</summary>
    public (double X, double Y) ToWall(PixelPoint at)
    {
        var point = toWall.Map(at.X, at.Y);
        return (point.X, point.Y);
    }

    public double Measure(PixelPoint from, PixelPoint to)
    {
        var (a, b) = (ToWall(from), ToWall(to));
        return Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
    }

    /// <summary>Pixels for a millimeter at a point of the wall, across and up on average.</summary>
    internal double PixelsPerMm(double x, double y)
    {
        var at = Project(x, y);
        return (at.DistanceTo(Project(x + 1, y)) + at.DistanceTo(Project(x, y + 1))) / 2;
    }

    /// <summary>
    /// The frame's width over its height once its true height is known too, or its true width when the ruler
    /// stands upright. Null when the two lengths cannot both be true.
    /// </summary>
    public double? AspectWith(KnownLength ruler, double otherMm)
    {
        if (ruler.LengthMm is not { } length)
            return null;
        var (across, up) = Shares(ruler);
        var isLevel = IsLevel(ruler);
        var (along, beside) = isLevel ? (across, up) : (up, across);
        var left = length * length - beside * otherMm * (beside * otherMm);
        if (along <= 0 || left <= 0)
            return null;
        var found = Math.Sqrt(left) / along;
        return isLevel ? found / otherMm : otherMm / found;
    }

    /// <summary>True when the ruler lies more across the wall than up it.</summary>
    public bool IsLevel(KnownLength ruler)
    {
        var (across, up) = Shares(ruler);
        return across * WidthMm >= up * HeightMm;
    }

    private (double Across, double Up) Shares(KnownLength ruler)
    {
        var (a, b) = (ToWall(ruler.From), ToWall(ruler.To));
        return (Math.Abs(a.X - b.X) / WidthMm, Math.Abs(a.Y - b.Y) / HeightMm);
    }

    private static double HeightFor(SignMockup mockup, double aspect, double assumedWidthMm)
    {
        if (mockup.Ruler.LengthMm is not { } length)
            return assumedWidthMm / aspect;
        var frame = mockup.Frame;
        var toSquare = Homography.FromUnitSquare(frame.BottomLeft, frame.BottomRight, frame.TopRight, frame.TopLeft)
            .Inverse();
        var (a, b) = (toSquare.Map(mockup.Ruler.From.X, mockup.Ruler.From.Y),
            toSquare.Map(mockup.Ruler.To.X, mockup.Ruler.To.Y));
        return length / Math.Sqrt(Math.Pow((a.X - b.X) * aspect, 2) + Math.Pow(a.Y - b.Y, 2));
    }

    private static Triple Unproject(Triple column, double focal) => new(column.X / focal, column.Y / focal, column.Z);

    /// <summary>In pixels of the photo.</summary>
    private static double FocalOf(SignMockup mockup, Homography square)
    {
        var diagonal = Math.Sqrt(Math.Pow(mockup.PhotoWidth, 2) + Math.Pow(mockup.PhotoHeight, 2));
        if (mockup.Focal35Mm is > 5 and < 500)
            return mockup.Focal35Mm.Value / Diagonal35Mm * diagonal;
        // Level and upright lines are square to each other, which only one lens makes of these corners.
        var (g, h) = (square.A.Z, square.B.Z);
        if (Math.Abs(g) > ClearConvergence && Math.Abs(h) > ClearConvergence)
        {
            var squared = -(square.A.X * square.B.X + square.A.Y * square.B.Y) / (g * h);
            var found = Math.Sqrt(Math.Max(0, squared)) / diagonal * Diagonal35Mm;
            if (found is > 12 and < 120)
                return found / Diagonal35Mm * diagonal;
        }
        return UsualFocal35Mm / Diagonal35Mm * diagonal;
    }
}
