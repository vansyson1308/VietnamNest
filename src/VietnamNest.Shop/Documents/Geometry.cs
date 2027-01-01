namespace VietnamNest.Shop.Documents;

/// <summary>A rectangle on a page, in millimeters from the top left corner.</summary>
internal readonly record struct Box(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public double CenterX => X + Width / 2;
    public double CenterY => Y + Height / 2;

    public Box Shrink(double by) => new(X + by, Y + by, Width - 2 * by, Height - 2 * by);
}

/// <summary>Turns drawing coordinates, Y up, into page coordinates, Y down.</summary>
/// <param name="X">Where the drawing's origin lands on the page.</param>
/// <param name="Y">Where the drawing's origin lands on the page.</param>
internal readonly record struct Placement(double Scale, double X, double Y)
{
    public double PageX(double x) => X + x * Scale;
    public double PageY(double y) => Y - y * Scale;

    /// <summary>The largest scale that shows bounds inside a box, centered in it.</summary>
    public static Placement Fit(Bounds bounds, Box box)
    {
        var scale = Math.Min(box.Width / Math.Max(bounds.Width, 1e-6), box.Height / Math.Max(bounds.Height, 1e-6));
        return new Placement(scale, box.CenterX - (bounds.MinX + bounds.MaxX) / 2 * scale,
            box.CenterY + (bounds.MinY + bounds.MaxY) / 2 * scale);
    }
}

/// <summary>The extent of a drawing, Y up.</summary>
internal readonly record struct Bounds(double MinX, double MinY, double MaxX, double MaxY)
{
    public double Width => MaxX - MinX;
    public double Height => MaxY - MinY;

    public static Bounds Of(Shapes.Region region) => new(region.MinX, region.MinY, region.MaxX, region.MaxY);

    public Bounds Include(Bounds other) => new(Math.Min(MinX, other.MinX), Math.Min(MinY, other.MinY),
        Math.Max(MaxX, other.MaxX), Math.Max(MaxY, other.MaxY));

    public Bounds Grow(double by) => new(MinX - by, MinY - by, MaxX + by, MaxY + by);
}
