using VietnamNest.Shop.Signs.Strokes;

namespace VietnamNest.Shop.Leds;

/// <summary>Finds how large a piece must be drawn before modules light all of it.</summary>
internal static class LitPiece
{
    private const double LargestScale = 20;
    private const double CloseEnough = 1.05;

    // Nobody makes a letter taller than this because one corner of it is dark.
    private const double TallestAdvisedMm = 3000;

    // "From this height up" is tried at heights this much larger too.
    private static readonly double[] HeightsTried = [1, 1.05, 1.1, 1.2, 1.35, 1.5, 1.75];

    /// <summary>
    /// The smallest letter height, in whole centimeters, at which this piece can be lit, or null when no
    /// sensible size does. Each answer is checked by laying the modules at exactly that height.
    /// </summary>
    /// <param name="height">The letter's height as the piece is drawn now.</param>
    /// <param name="fitAt">The modules to lay when the letter is drawn at this scale.</param>
    /// <param name="mapAt">The piece read afresh at this scale, as it will be once the letter has that height.</param>
    public static double? SmallestHeight(StrokeMap map, double height, bool isLitNow, Func<double, ModuleFit> fitAt,
        Func<double, StrokeMap> mapAt)
    {
        var tooSmall = fitAt(1).NarrowestStroke / (2 * map.Field.Deepest);
        if (!isLitNow)
            tooSmall = Math.Max(1, tooSmall);
        var works = isLitNow ? 1 : 1.1 * tooSmall;
        if (IsTooLarge(works))
            return isLitNow ? height : null;
        while (!IsLit(works))
        {
            (tooSmall, works) = (works, works * 1.25);
            if (IsTooLarge(works))
                return isLitNow ? height : null;
        }
        while (works / tooSmall > CloseEnough)
        {
            var middle = Math.Sqrt(works * tooSmall);
            if (IsLit(middle))
                works = middle;
            else
                tooSmall = middle;
        }
        return RoundUp(works);

        bool IsTooLarge(double scale) => scale > LargestScale || scale * height > TallestAdvisedMm;

        bool IsLit(double scale) => ModulePlacer.Place(map, fitAt(scale).Shrink(scale)).DarkPoints.Count == 0;

        double? RoundUp(double scale)
        {
            var first = Math.Ceiling(scale * height / 10 - 1e-6) * 10;
            if (!isLitNow)
                return LitFrom(height, first, fitAt, mapAt);
            for (var rounded = first; rounded < 2 * first; rounded += 10)
            {
                if (isLitNow && rounded >= height)
                    return height;
                if (IsLit(rounded / height))
                    return rounded;
            }
            return null;
        }

    }

    /// <summary>
    /// The smallest height from <paramref name="first"/> up at which the piece is lit. The shop will do as told
    /// and look again, so this is measured the way it will be then.
    /// </summary>
    public static double? LitFrom(double height, double first, Func<double, ModuleFit> fitAt,
        Func<double, StrokeMap> mapAt)
    {
        for (var from = first; from < 3 * first && from <= TallestAdvisedMm;)
        {
            var dark = HeightsTried.Select(factor => Math.Ceiling(from * factor / 10 - 1e-6) * 10)
                .FirstOrDefault(tried => !IsLitAt(tried / height, fitAt, mapAt));
            if (dark == 0)
                return from;
            from = dark + 10;
        }
        return null;
    }

    public static bool IsLitAt(double scale, Func<double, ModuleFit> fitAt, Func<double, StrokeMap> mapAt) =>
        ModulePlacer.Place(mapAt(scale), fitAt(scale)).DarkPoints.Count == 0;
}
