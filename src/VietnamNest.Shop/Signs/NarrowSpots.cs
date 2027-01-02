using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs;

/// <summary>Measures the narrowest slit between strokes, and the narrowest stroke, when they matter.</summary>
internal static class NarrowSpots
{
    private const double Smallest = 0.5;

    // Rounding a corner changes a little area too, a pointed end or the bottom of a V more: up to this many
    // times the width squared at 9 degrees. A V is as tight at any size, so it must not be taken for a slit.
    private const double CornerShare = 3;
    private const double LeastArea = 3;

    // A short hairline loses less area than a rounded corner at the width asked for, but more at its own.
    private const double WidthStep = 1.6;

    /// <summary>The narrowest slit, or null when a tool this wide gets into every one.</summary>
    public static double? FindGap(Region shape, double toolWidth) => Narrowest(toolWidth, width =>
        shape.Offset(width / 2).Offset(-width / 2).Subtract(shape));

    /// <summary>
    /// The narrowest strip between two openings, or null when each is at least this wide. Two curves come close
    /// on too short a length for <see cref="FindGap"/>.
    /// </summary>
    public static double? FindStripBetween(Region openings, double least)
    {
        var apart = openings.Pieces().Count;
        return NarrowestWhere(least, width => openings.Offset(width / 2).Pieces().Count < apart);
    }

    /// <summary>How far apart two shapes are, or null when it is at least this much.</summary>
    public static double? FindDistance(Region first, Region second, double least) =>
        NarrowestWhere(least, width => !first.Offset(width).Intersect(second).IsEmpty);

    /// <summary>The narrowest stroke, or null when every stroke is at least this wide.</summary>
    public static double? FindStroke(Region shape, double least) => Narrowest(least, width =>
        shape.Subtract(shape.Offset(-width / 2).Offset(width / 2)));

    // Everything narrower than a width disappears in the change; the first width where that happens is it.
    private static double? Narrowest(double widest, Func<double, Region> changedAt) =>
        NarrowestWhere(widest, width => changedAt(width).Pieces()
            .Any(piece => piece.Area > Math.Max(LeastArea, CornerShare * width * width)));

    private static double? NarrowestWhere(double widest, Func<double, bool> hasSpot)
    {
        var widths = new List<double>();
        for (var width = widest; width > Smallest; width /= WidthStep)
            widths.Add(width);
        var wider = widths.FindLast(width => hasSpot(width));
        if (wider == 0)
            return null;
        var narrower = Smallest;
        while (wider - narrower > 0.02)
        {
            var middle = (narrower + wider) / 2;
            if (hasSpot(middle))
                wider = middle;
            else
                narrower = middle;
        }
        return Math.Round(wider, 1);
    }
}
