using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Pricing;

/// <summary>A sign and the price the shop chose for it.</summary>
public sealed record SignOffer(SignBuild Build, SellingPrice Price);

/// <summary>Turns chosen prices into the quote the customer gets.</summary>
public static class QuoteBuilder
{
    /// <summary>The unit on every sign's line, and on no other.</summary>
    public const string SignUnit = "bộ";

    private const string ExtraUnit = "trọn gói";
    private const string MinimumTopUp = "Bù cho đủ giá tối thiểu";

    public static Quote ForSigns(IReadOnlyList<SignOffer> signs, IReadOnlyList<QuoteLine> extras,
        PriceBook prices) =>
        Finish([.. signs.Select(LineOf), .. extras], 0, prices);

    /// <summary>
    /// Applies the discount tier the cutting reaches. Sheets are sold at little over their cost, so they and the
    /// lines typed by hand are left out of it.
    /// </summary>
    public static Quote ForLaser(LaserEstimate estimate, IReadOnlyList<QuoteLine> extras, PriceBook prices)
    {
        QuoteLine[] lines = [.. estimate.Lines, .. extras];
        var percent = DiscountFor(estimate.CuttingVnd, lines.Sum(line => line.AmountVnd), prices);
        var quote = Finish(lines, percent, prices);
        return percent > 0 ? quote with { DiscountedVnd = estimate.CuttingVnd } : quote;
    }

    /// <summary>A line the shop types in: installing, a steel frame, a timer.</summary>
    public static QuoteLine Extra(string description, long amountVnd, long costVnd = 0,
        string unit = ExtraUnit) => new()
        {
            Description = description,
            Unit = unit,
            UnitPriceVnd = amountVnd,
            CostVnd = costVnd,
        };

    /// <summary>How many typed lines nobody gave a cost: the profit shown is too high by that.</summary>
    public static int LinesWithoutCost(Quote quote) => quote.Lines.Count(line =>
        line is { Unit: ExtraUnit, CostVnd: 0, AmountVnd: > 0 });

    /// <summary>", chưa trừ vốn 2 khoản thêm", or empty when every typed line has its cost.</summary>
    public static string MissingCostNote(Quote quote) => LinesWithoutCost(quote) is > 0 and var count
        ? $", chưa trừ vốn {count} khoản thêm"
        : "";

    /// <summary>True for the line that lifts a small order to the minimum: an amount, not goods.</summary>
    public static bool IsMinimumTopUp(QuoteLine line) =>
        line.Description.StartsWith(MinimumTopUp, StringComparison.Ordinal);

    /// <summary>The tier the cutting reaches, or none when it would take the job below the minimum.</summary>
    public static double DiscountFor(long cuttingVnd, long subtotalVnd, PriceBook prices)
    {
        var percent = prices.Discounts.Where(tier => cuttingVnd >= tier.FromVnd)
            .OrderBy(tier => tier.FromVnd).LastOrDefault()?.Percent ?? 0;
        return subtotalVnd - cuttingVnd * percent / 100 >= prices.MinimumJobVnd ? percent : 0;
    }

    /// <summary>"Chiết khấu 10% tiền cắt": what the discount is taken from, so it can be checked.</summary>
    public static string DiscountName(Quote quote)
    {
        var percent = $"{PriceText.Number(quote.DiscountPercent)}%";
        return quote.DiscountedVnd is null ? $"Chiết khấu {percent}" : $"Chiết khấu {percent} tiền cắt";
    }

    private static Quote Finish(QuoteLine[] lines, double discountPercent, PriceBook prices)
    {
        var missing = prices.MinimumJobVnd - lines.Sum(line => line.AmountVnd);
        if (lines.Length > 0 && missing > 0)
        {
            lines =
            [
                .. lines,
                Extra($"{MinimumTopUp} {VietnameseMoney.Format(prices.MinimumJobVnd)}", missing, unit: "đơn"),
            ];
        }
        return new Quote { Lines = lines, DiscountPercent = discountPercent, VatPercent = prices.VatPercent };
    }

    private static QuoteLine LineOf(SignOffer offer) => new()
    {
        Description = Describe(offer.Build),
        Unit = SignUnit,
        Quantity = offer.Price.Copies,
        UnitPriceVnd = offer.Price.UnitVnd,
        CostVnd = offer.Price.CostVnd,
    };

    private static string Describe(SignBuild build)
    {
        var letters = SignLetters.Of(build.Artwork);
        var name = NameOf(build.Spec);
        var title = name.Length > 0 ? $"Biển “{name}”" : "Biển chữ";
        var size = Size(build.Artwork.WidthMm, build.Artwork.HeightMm);
        var heights = letters.Count == 0 ? "" : $", {letters.Count} chữ cao {HeightRange(letters)} mm";
        var color = build.Spec.FaceColor.Length > 0 ? $", mặt màu {build.Spec.FaceColor}" : "";
        return $"{title}, {build.Spec.Construction.Name}{color}{heights}, khung {size}{PanelOf(build)}";
    }

    private static string PanelOf(SignBuild build)
    {
        if (build.Artwork.Glyphs.Count == 0 || (build.Spec.Panel is null && !build.Spec.Construction.IsPanel))
            return "";
        var panel = BackgroundPanel.SizeOf(build.Spec, build.Artwork);
        return $", tấm nền {Size(panel.WidthMm, panel.HeightMm)}";
    }

    private static string Size(double width, double height) =>
        $"{PriceText.Number(width, 0)} x {PriceText.Number(height, 0)} mm";

    /// <summary>The name the shop gave the sign, else what it says.</summary>
    public static string NameOf(SignSpec sign) => sign.Name.Length > 0
        ? sign.Name
        : string.Join(" ", sign.Lines.Select(line => line.Text.Trim()).Where(text => text.Length > 0));

    private static string HeightRange(IReadOnlyList<SignGlyph> letters)
    {
        var (low, high) = (letters.Min(letter => letter.HeightMm), letters.Max(letter => letter.HeightMm));
        return high - low < 1 ? PriceText.Number(high, 0) : $"{PriceText.Number(low, 0)}-{PriceText.Number(high, 0)}";
    }
}
