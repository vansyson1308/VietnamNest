using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs;

/// <summary>Measures the narrowest slit between strokes, and the narrowest stroke, when they matter.</summary>
internal static class NarrowSpots
{
    private const double Smallest = 0.5;

    // Rounding a corner changes a little area too, and a pointed end more: this many times the width squared.
    private const double CornerShare = 1;
    private const double PointShare = 3;
    private const double LeastArea = 3;

    /// <summary>The narrowest slit, or null when a tool this wide gets into every one.</summary>
    public static double? FindGap(Region shape, double toolWidth) => Narrowest(toolWidth, CornerShare, width =>
        shape.Offset(width / 2).Offset(-width / 2).Subtract(shape));

    /// <summary>The narrowest stroke, or null when every stroke is at least this wide.</summary>
    public static double? FindStroke(Region shape, double least) => Narrowest(least, PointShare, width =>
        shape.Subtract(shape.Offset(-width / 2).Offset(width / 2)));

    // Everything narrower than a width disappears in the change; the first width where that happens is it.
    private static double? Narrowest(double widest, double share, Func<double, Region> changedAt)
    {
        if (widest <= Smallest || !HasSpot(widest))
            return null;
        var (narrower, wider) = (Smallest, widest);
        while (wider - narrower > 0.02)
        {
            var middle = (narrower + wider) / 2;
            if (HasSpot(middle))
                wider = middle;
            else
                narrower = middle;
        }
        return Math.Round(wider, 1);

        bool HasSpot(double width) =>
            changedAt(width).Pieces().Any(piece => piece.Area > Math.Max(LeastArea, share * width * width));
    }
}
