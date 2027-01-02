namespace VietnamNest.Shop.Mockups;

/// <summary>Four corners on a photo of something that is a level rectangle on the wall.</summary>
public sealed record WallFrame(PixelPoint TopLeft, PixelPoint TopRight, PixelPoint BottomRight, PixelPoint BottomLeft)
{
    // Smaller corners than this make the surface run to a line.
    private const double SmallestShare = 0.02;

    /// <summary>Clockwise from the upper left.</summary>
    public IReadOnlyList<PixelPoint> Corners() => [TopLeft, TopRight, BottomRight, BottomLeft];

    public WallFrame WithCorner(int index, PixelPoint at) => index switch
    {
        0 => this with { TopLeft = at },
        1 => this with { TopRight = at },
        2 => this with { BottomRight = at },
        _ => this with { BottomLeft = at },
    };

    public WallFrame Move(double dx, double dy) => Map(p => new PixelPoint(p.X + dx, p.Y + dy));

    /// <summary>True when the corners can be a rectangle seen from the front: in order, none folded in.</summary>
    public bool IsUsable
    {
        get
        {
            var corners = Corners();
            var areas = Enumerable.Range(0, 4).Select(i => Turn(corners[i], corners[(i + 1) % 4], corners[(i + 2) % 4]))
                .ToList();
            var longest = Enumerable.Range(0, 4).Max(i => corners[i].DistanceTo(corners[(i + 1) % 4]));
            return longest > 4 && areas.Min() > SmallestShare * longest * longest * 0.5 && areas.Min() > 4;
        }
    }

    internal WallFrame Map(Func<PixelPoint, PixelPoint> change) =>
        new(change(TopLeft), change(TopRight), change(BottomRight), change(BottomLeft));

    private static double Turn(PixelPoint a, PixelPoint b, PixelPoint c) =>
        (b.X - a.X) * (c.Y - b.Y) - (b.Y - a.Y) * (c.X - b.X);
}

/// <summary>Something on the wall whose true length the shop knows, such as the width of the door.</summary>
public sealed record KnownLength(PixelPoint From, PixelPoint To, double? LengthMm = null);

public enum Sunlight
{
    FromLeft,
    FromRight,
    Overcast,
}

/// <summary>Painted over something that stands in front of the sign: a cable, a branch.</summary>
/// <param name="KeepsAll">
/// True keeps everything under the brush; false only what stands out from the wall behind it, which is how a
/// thin cable is kept without a strip of wall around it.
/// </param>
public sealed record CoverStroke(IReadOnlyList<PixelPoint> Points, double Radius, bool KeepsAll);

/// <summary>How one sign is shown on a photo of the customer's house. All places are in the photo's pixels.</summary>
public sealed record SignMockup
{
    /// <summary>The photo's name in <see cref="Storage.PhotoStore"/>.</summary>
    public required string Photo { get; init; }
    public required int PhotoWidth { get; init; }
    public required int PhotoHeight { get; init; }

    /// <summary>The lens as a 35 mm camera's, when the phone wrote it into the photo.</summary>
    public double? Focal35Mm { get; init; }

    public required WallFrame Frame { get; init; }
    public required KnownLength Ruler { get; init; }

    /// <summary>The frame's true width over its height, when the shop corrected it; null works it out.</summary>
    public double? FrameAspect { get; init; }

    /// <summary>The middle of the sign as a share of the frame, from its lower left corner.</summary>
    public double CenterX { get; init; } = 0.5;
    public double CenterY { get; init; } = 0.5;

    /// <summary>The size on the photo over the size in the order.</summary>
    public double Scale { get; init; } = 1;

    public bool IsNight { get; init; }
    public Sunlight Sun { get; init; }

    /// <summary>Paints plain wall over what is in the frame now.</summary>
    public bool HidesOldSign { get; init; }

    public IReadOnlyList<CoverStroke> Covers { get; init; } = [];

    /// <summary>Gets a page in the printed quote.</summary>
    public bool IsInQuote { get; init; } = true;
}

/// <summary>A mockup and which sign of its order it shows.</summary>
public sealed record OrderMockup(int Sign, SignMockup Mockup);
