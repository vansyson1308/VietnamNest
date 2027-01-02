using VietnamNest.Shop.Signs.Strokes;

namespace VietnamNest.Shop.Leds;

/// <summary>Finds how large a piece must be drawn before modules light all of it.</summary>
internal static class LitPiece
{
    // Nobody makes a letter this many times larger to light it; another kind of letter is the answer then.
    private const double LargestScale = 5;

    // A thin letter of 80 mm needs more than that, and up to this height it is still told.
    private const double AlwaysAdvisedMm = 1500;

    private const double CloseEnough = 1.05;

    // Some shapes stay dark at any height. After a few close tries the steps get longer, and then it gives up.
    private const int ExactAttempts = 6;
    private const int MostAttempts = 12;
    private const double LongerStep = 1.04;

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
    /// <param name="isLitAt">Whether modules light the piece when it is read afresh at this letter height.</param>
    public static double? SmallestHeight(StrokeMap map, double height, bool isLitNow, Func<double, ModuleFit> fitAt,
        Func<double, bool> isLitAt)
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

        bool IsTooLarge(double scale) => scale * height > TallestFor(height);

        bool IsLit(double scale) => ModulePlacer.Place(map, fitAt(scale).Shrink(scale)).DarkPoints.Count == 0;

        double? RoundUp(double scale)
        {
            var first = Math.Ceiling(scale * height / 10 - 1e-6) * 10;
            if (!isLitNow)
                return LitFrom(height, first, isLitAt);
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
    /// The smallest letter height from <paramref name="first"/> up at which the piece is lit. The shop will do as told
    /// and look again, so this is measured the way it will be then.
    /// </summary>
    public static double? LitFrom(double height, double first, Func<double, bool> isLitAt)
    {
        var tallest = TallestFor(height);
        var from = first;
        for (var attempt = 0; attempt < MostAttempts && from <= tallest; attempt++)
        {
            var dark = HeightsTried.Select(factor => Math.Ceiling(from * factor / 10 - 1e-6) * 10)
                .FirstOrDefault(tried => !isLitAt(tried));
            if (dark == 0)
                return from;
            from = attempt < ExactAttempts ? dark + 10 : Math.Ceiling(dark * LongerStep / 10) * 10;
        }
        return null;
    }

    private static double TallestFor(double height) =>
        Math.Min(TallestAdvisedMm, Math.Max(AlwaysAdvisedMm, LargestScale * height));
}
