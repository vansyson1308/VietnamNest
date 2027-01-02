using PdfSharp.Drawing;

namespace VietnamNest.Shop.Documents;

internal enum TextAnchor
{
    Left,
    Center,
    Right,
}

/// <summary>Size in points, weight and color of a piece of text.</summary>
internal readonly record struct TextStyle(double Points, bool Bold, XColor Color)
{
    private const double LineSpacing = 1.36;
    private const double CapitalShare = 0.729;

    public static TextStyle Body { get; } = new(8.5, false, Ink.Text);
    public static TextStyle Strong { get; } = new(8.5, true, Ink.Text);
    public static TextStyle Small { get; } = new(7.2, false, Ink.Muted);
    public static TextStyle Label { get; } = new(7.2, true, Ink.Muted);

    /// <summary>From one line to the next, in millimeters.</summary>
    public double LineMm => Points * LineSpacing * PrintPage.MmPerPoint;

    /// <summary>Height of a capital letter, in millimeters.</summary>
    public double CapitalMm => Points * CapitalShare * PrintPage.MmPerPoint;
}
