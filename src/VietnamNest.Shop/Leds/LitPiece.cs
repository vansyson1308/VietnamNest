using VietnamNest.Shop.Signs.Strokes;

namespace VietnamNest.Shop.Leds;

/// <summary>Finds how large a piece must be drawn before modules light all of it.</summary>
internal static class LitPiece
{
    private const double LargestScale = 20;
    private const double CloseEnough = 1.05;

    /// <summary>
    /// The smallest letter height, in whole centimeters, at which this piece can be lit, or null when no
    /// sensible size does. Each answer is checked by laying the modules at exactly that height.
    /// </summary>
    /// <param name="height">The letter's height as the piece is drawn now.</param>
    /// <param name="fitAt">The modules to lay when the whole sign is drawn at this scale.</param>
    public static double? SmallestHeight(StrokeMap map, double height, bool isLitNow, Func<double, ModuleFit> fitAt)
    {
        var tooSmall = fitAt(1).NarrowestStroke / (2 * map.Field.Deepest);
        if (!isLitNow)
            tooSmall = Math.Max(1, tooSmall);
        var works = isLitNow ? 1 : 1.1 * tooSmall;
        while (!IsLit(works))
        {
            (tooSmall, works) = (works, works * 1.25);
            if (works > LargestScale)
                return null;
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

        bool IsLit(double scale) => ModulePlacer.Place(map, fitAt(scale).Shrink(scale)).DarkPoints.Count == 0;

        double? RoundUp(double scale)
        {
            var first = Math.Ceiling(scale * height / 10 - 1e-6) * 10;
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
}
