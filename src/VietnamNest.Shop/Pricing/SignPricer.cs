using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Pricing;

/// <summary>Works out what a sign costs the shop and what each way of pricing would charge for it.</summary>
public static class SignPricer
{
    /// <summary>
    /// The plans cover every copy of the sign. They decide the sheet cost only when whole sheets are
    /// charged; without them the used area plus waste stands in.
    /// </summary>
    public static SignEstimate Estimate(SignBuild build, IReadOnlyList<CutPlan> plans, PriceBook prices,
        CustomerKind customer, SheetCharge charge = SheetCharge.UsedArea) =>
        Reprice(build, Cost(build, plans, prices, charge), prices, customer);

    /// <summary>For a sign whose share of the sheets is already worked out, line by line for each material.</summary>
    internal static SignEstimate Estimate(SignBuild build, IReadOnlyList<CutPlan> plans, PriceBook prices,
        CustomerKind customer, IReadOnlyDictionary<string, IReadOnlyList<CostLine>> sheetLines) =>
        Reprice(build, new SignCosting(build, plans, prices, SheetCharge.UsedArea, sheetLines).Run(), prices, customer);

    /// <summary>The prices another customer group pays for a sign whose cost is already known.</summary>
    public static SignEstimate Reprice(SignBuild build, SignCost cost, PriceBook prices, CustomerKind customer)
    {
        var selling = new SignSelling(build, cost, prices, customer);
        var offers = selling.Run();
        return new SignEstimate(cost, offers, [.. cost.Notices, .. selling.Notices]);
    }

    public static SignCost Cost(SignBuild build, IReadOnlyList<CutPlan> plans, PriceBook prices,
        SheetCharge charge = SheetCharge.UsedArea) => new SignCosting(build, plans, prices, charge).Run();
}

/// <summary>Applies one customer group's price list to a sign.</summary>
internal sealed class SignSelling(SignBuild build, SignCost cost, PriceBook prices, CustomerKind customer)
{
    private readonly IReadOnlyList<SignGlyph> letters = SignLetters.Of(build.Artwork);
    private readonly List<SellingPrice> offers = [];
    private readonly List<Notice> notices = [];

    public IReadOnlyList<Notice> Notices => notices;

    private int Copies => Math.Max(1, build.Spec.Quantity);
    private long RoundTo => Math.Max(1, prices.RoundToVnd);

    public IReadOnlyList<SellingPrice> Run()
    {
        var lists = customer == CustomerKind.Trade ? prices.TradeSigns : prices.RetailSigns;
        var construction = build.Spec.Construction;
        if (lists.FirstOrDefault(item => item.ConstructionId == construction.Id) is { } list)
        {
            AddSquareMeter(list.PerSquareMeterVnd);
            AddCentimeter(list.PerCentimeterVnd);
            AddLetter(list);
            AddDevelopedArea(list.PerDevelopedSquareMeterVnd);
        }
        if (offers.Count == 0)
        {
            notices.Add(new Notice(NoticeLevel.Info,
                $"Bảng giá chưa có giá bán kiểu {construction.Name}. Chỉ tính được theo giá vốn."));
        }
        AddCostPlusMargin();
        return offers;
    }

    private void AddSquareMeter(long perSquareMeter)
    {
        if (perSquareMeter <= 0)
            return;
        var isPanel = build.Spec.Construction.IsPanel && letters.Count > 0;
        var panel = isPanel ? BackgroundPanel.SizeOf(build.Spec, build.Artwork) : null;
        var width = panel?.WidthMm ?? build.Artwork.WidthMm;
        var height = panel?.HeightMm ?? build.Artwork.HeightMm;
        var area = SheetPricing.ToSquareMeters(width * height);
        Offer(PriceMethod.SquareMeter, isPanel ? "Theo m² tấm biển" : "Theo m² khung bao", area * perSquareMeter,
            $"{PriceText.Number(width / 1000)} x {PriceText.Number(height / 1000)} m = "
            + $"{PriceText.Number(area)} m² x {VietnameseMoney.Format(perSquareMeter)}");
    }

    private void AddCentimeter(long perCentimeter)
    {
        if (perCentimeter <= 0 || letters.Count == 0)
            return;
        var centimeters = letters.Sum(letter => letter.HeightMm) / 10;
        Offer(PriceMethod.Centimeter, "Theo cm chiều cao chữ", centimeters * perCentimeter,
            $"{letters.Count} chữ, cộng {PriceText.Number(centimeters)} cm x {VietnameseMoney.Format(perCentimeter)}");
    }

    private void AddLetter(SignPrices list)
    {
        if (list.PerLetter.Count == 0 || letters.Count == 0)
            return;
        var parts = new List<string>();
        var total = 0L;
        foreach (var group in letters.GroupBy(letter => Math.Round(letter.HeightMm, 1)).OrderBy(group => group.Key))
        {
            var tier = list.PerLetter.FirstOrDefault(tier => group.Key >= tier.FromMm && group.Key < tier.ToMm);
            var height = PriceText.Number(group.Key);
            if (tier is null)
            {
                notices.Add(new Notice(NoticeLevel.Info,
                    $"Không có bậc giá theo chữ cho chữ cao {height} mm, nên bỏ cách tính này."));
                return;
            }
            total += group.Count() * tier.PriceVnd;
            parts.Add($"{group.Count()} chữ cao {height} mm x {VietnameseMoney.Format(tier.PriceVnd)}");
        }
        if (list.LettersExcludePower)
            total += AddFromCost(CostGroup.Power, "nguồn", parts);
        Offer(PriceMethod.Letter, "Theo chữ", total, string.Join(" + ", parts));
    }

    private void AddDevelopedArea(long perSquareMeter)
    {
        if (perSquareMeter <= 0)
            return;
        var face = SheetPricing.ToSquareMeters(build.Artwork.Glyphs.Sum(glyph => glyph.Shape.Area));
        var sides = SheetPricing.ToSquareMeters(build.Returns.Sum(strip =>
            (strip.LengthMm - strip.JoinMm) * strip.HeightMm));
        var parts = new List<string>
        {
            $"mặt {PriceText.Number(face)} m² + thành {PriceText.Number(sides)} m² x "
                + VietnameseMoney.Format(perSquareMeter),
        };
        var total = SheetPricing.Round((face + sides) * perSquareMeter);
        total += AddFromCost(CostGroup.Led, "LED", parts) + AddFromCost(CostGroup.Power, "nguồn", parts);
        Offer(PriceMethod.DevelopedArea, "Theo diện tích mặt và thành", total, string.Join(" + ", parts));
    }

    private void AddCostPlusMargin()
    {
        var margin = prices.TargetMarginPercent;
        if (cost.TotalVnd <= 0 || margin is < 0 or >= 100)
            return;
        var steps = (long)Math.Ceiling(cost.TotalVnd / (1 - margin / 100) / (RoundTo * Copies) - 1e-9);
        offers.Add(Price(PriceMethod.CostPlusMargin, "Theo giá vốn cộng lãi", steps * RoundTo,
            $"Giá vốn {VietnameseMoney.Format(cost.TotalVnd)}, lãi {PriceText.Number(margin)}% trên giá bán"));
    }

    /// <summary>Adds what the price leaves out, at the price list: parts are sold on at what they cost.</summary>
    private long AddFromCost(CostGroup group, string name, List<string> parts)
    {
        var amount = cost.Lines.Where(line => line.Group == group).Sum(line => line.AmountVnd) / Copies;
        if (amount > 0)
            parts.Add($"{name} {VietnameseMoney.Format(amount)}");
        return amount;
    }

    private void Offer(PriceMethod method, string name, double vnd, string explanation)
    {
        var panel = PanelVnd(out var panelText);
        var unit = SheetPricing.Round((vnd + panel) / RoundTo) * RoundTo;
        offers.Add(Price(method, name, unit, explanation + panelText));
    }

    private SellingPrice Price(PriceMethod method, string name, long unit, string explanation) => new()
    {
        Method = method,
        Name = name,
        Explanation = explanation,
        UnitVnd = unit,
        Copies = Copies,
        CostVnd = cost.TotalVnd,
        TargetMarginPercent = prices.TargetMarginPercent,
        CostIsComplete = cost.IsComplete,
    };

    /// <summary>The background behind standing letters, which the price of the letters never covers.</summary>
    private double PanelVnd(out string text)
    {
        text = "";
        if (build.Spec.Construction.IsPanel || build.Spec.Panel is not { } panel)
            return 0;
        var rate = customer == CustomerKind.Trade
            ? prices.TradePanelPerSquareMeterVnd
            : prices.RetailPanelPerSquareMeterVnd;
        if (rate <= 0)
        {
            var missing = new Notice(NoticeLevel.Warning, "Chưa có giá nền biển, giá bán đang thiếu phần nền.");
            if (!notices.Contains(missing))
                notices.Add(missing);
            return 0;
        }
        var area = SheetPricing.ToSquareMeters(panel.WidthMm * panel.HeightMm);
        text = $" + nền {PriceText.Number(area)} m² x {VietnameseMoney.Format(rate)}";
        return area * rate;
    }
}
