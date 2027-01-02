using VietnamNest.Shop.Cutting;

namespace VietnamNest.Shop.Pricing;

/// <summary>Sheets of one kind and price that a plan opens.</summary>
internal sealed record OpenedSheets(string Name, int Count, long PriceVnd);

/// <summary>What sheets cost, by the sheet or by the area used.</summary>
internal static class SheetPricing
{
    private const double SquareMillimetersPerSquareMeter = 1e6;

    /// <summary>
    /// Price of a square meter: of the full sheet the plan opens, else of the first size that has a
    /// price, else by weight. Zero when the shop has not priced the material.
    /// </summary>
    public static double PerSquareMeter(SheetMaterial material, CutPlan? plan = null)
    {
        var planned = plan?.Sheets.Select(sheet => sheet.Stock)
            .FirstOrDefault(stock => stock.OffcutId is null && stock.PriceVnd > 0);
        if (planned is not null)
            return planned.PriceVnd / ToSquareMeters(planned.LengthMm * planned.WidthMm);
        var size = material.Sizes.FirstOrDefault(size => material.PriceOf(size) > 0);
        return size is null
            ? material.WeightKg(SquareMillimetersPerSquareMeter) * material.PricePerKgVnd
            : material.PriceOf(size) / ToSquareMeters(size.WidthMm * size.LengthMm);
    }

    /// <summary>What a piece of a sheet is worth at the sheet's own price.</summary>
    public static long ValueOf(SheetMaterial material, double areaMm2) =>
        Round(PerSquareMeter(material) * ToSquareMeters(areaMm2));

    /// <summary>The sheets a plan opens, grouped. An offcut is worth its share of a full sheet.</summary>
    public static IReadOnlyList<OpenedSheets> Opened(SheetMaterial material, CutPlan plan)
    {
        var perSquareMeter = PerSquareMeter(material, plan);
        return plan.Sheets
            .Select(sheet => (
                Name: NameOf(SheetColors.NameOf(material, sheet.Stock.Color), sheet.Stock), Price: PriceOf(sheet)))
            .GroupBy(sheet => sheet)
            .Select(group => new OpenedSheets(group.Key.Name, group.Count(), group.Key.Price))
            .ToList();

        long PriceOf(CutSheet sheet) => sheet.Stock.PriceVnd > 0
            ? sheet.Stock.PriceVnd
            : Round(perSquareMeter * ToSquareMeters(sheet.SheetArea));
    }

    public static double ToSquareMeters(double areaMm2) => areaMm2 / SquareMillimetersPerSquareMeter;

    public static long Round(double vnd) => (long)Math.Round(vnd, MidpointRounding.AwayFromZero);

    private static string NameOf(string material, SheetStock stock)
    {
        var size = $"{PriceText.Number(stock.WidthMm)} x {PriceText.Number(stock.LengthMm)}";
        return stock.OffcutId is null ? $"{material}, tấm {size}" : $"{material}, tấm thừa {stock.Name}";
    }
}
