using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs;

/// <summary>Divides a background panel that is larger than the sheets it is cut from.</summary>
internal static class PanelSeams
{
    /// <summary>
    /// The columns to cut, left to right, as X ranges. Seams go between letters where they can. The
    /// second value is false when the panel is too tall to make from one row of sheets.
    /// </summary>
    public static (IReadOnlyList<(double Left, double Right)> Columns, bool Fits) Divide(
        Region panel, string materialId, PriceBook prices, IEnumerable<Region> letters)
    {
        var (longSide, shortSide) = LargestSheet(materialId, prices);
        // Measured off a drawn rectangle, so a panel as large as the sheet may come out a hair larger.
        var (width, height) = (Math.Round(panel.Width, 2), Math.Round(panel.Height, 2));
        if (Math.Max(width, height) <= longSide && Math.Min(width, height) <= shortSide)
            return ([(panel.MinX, panel.MaxX)], true);
        if (height > longSide)
            return ([(panel.MinX, panel.MaxX)], false);
        var widest = (height <= shortSide ? longSide : shortSide) - 2 * SheetRoom.MarginMm;
        return (Columns(panel.MinX, panel.MaxX, widest, GapsBetween(letters)), true);
    }

    public static (double Long, double Short) LargestSheet(string materialId, PriceBook prices)
    {
        var sizes = prices.Material(materialId)?.Sizes ?? [];
        var largest = sizes.MaxBy(size => size.WidthMm * size.LengthMm) ?? new SheetSize(1220, 2440, 0);
        return (Math.Max(largest.WidthMm, largest.LengthMm), Math.Min(largest.WidthMm, largest.LengthMm));
    }

    private static List<(double, double)> Columns(double left, double right, double widest, List<double> gaps)
    {
        var columns = new List<(double, double)>();
        while (right - left > widest)
        {
            var furthest = left + widest;
            var start = left;
            var seam = gaps.Where(gap => gap > start + widest / 2 && gap <= furthest).DefaultIfEmpty(furthest).Max();
            columns.Add((left, seam));
            left = seam;
        }
        columns.Add((left, right));
        return columns;
    }

    // The middle of every clear vertical gap between letters, on all lines at once.
    private static List<double> GapsBetween(IEnumerable<Region> letters)
    {
        var gaps = new List<double>();
        double? reached = null;
        foreach (var letter in letters.OrderBy(letter => letter.MinX))
        {
            if (reached is { } end && letter.MinX > end)
                gaps.Add((end + letter.MinX) / 2);
            reached = Math.Max(reached ?? letter.MaxX, letter.MaxX);
        }
        return gaps;
    }
}
