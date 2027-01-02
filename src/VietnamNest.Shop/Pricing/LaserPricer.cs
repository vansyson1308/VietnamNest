using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Pricing;

/// <summary>One drawing of a cutting job, measured and priced per piece. The price leaves the sheet out.</summary>
public sealed record LaserItemPrice
{
    /// <summary>Its place in <see cref="LaserJob.Items"/>; prices come grouped by material.</summary>
    public int ItemIndex { get; init; }
    public required string Name { get; init; }
    public required string MaterialName { get; init; }
    public required int Quantity { get; init; }
    public required double CutMeters { get; init; }

    /// <summary>One for the outline and one for every hole.</summary>
    public required int Pierces { get; init; }
    public required double AreaMm2 { get; init; }
    public required double WeightKg { get; init; }

    /// <summary>Null when the price list has no cutting price for it.</summary>
    public long? CuttingVnd { get; init; }
}

/// <summary>A cutting job priced, ready for <see cref="QuoteBuilder"/>.</summary>
public sealed record LaserEstimate
{
    public IReadOnlyList<LaserItemPrice> Items { get; init; } = [];
    public IReadOnlyList<QuoteLine> Lines { get; init; } = [];

    /// <summary>Cutting, piercing and the rush charge, without sheets: what a discount tier applies to.</summary>
    public long CuttingVnd { get; init; }

    /// <summary>Estimated time on the machine; null when a speed is missing.</summary>
    public double? MachineHours { get; init; }

    public IReadOnlyList<Notice> Notices { get; init; } = [];

    /// <summary>False when something has no price, so the quote must not go out yet.</summary>
    public bool IsPriced => Notices.All(notice => notice.Level != NoticeLevel.Problem);

    /// <summary>False when a cost is missing, so the profit shown is too high.</summary>
    public bool CostIsComplete { get; init; } = true;
}

/// <summary>Prices cutting by the meter and the pierce, and sheets the way the customer pays for them.</summary>
public static class LaserPricer
{
    /// <param name="kept">The leftovers of these plans that go back on the shelf.</param>
    public static LaserEstimate Estimate(LaserJob job, IReadOnlyList<CutPlan> plans, PriceBook prices,
        IReadOnlyList<OffcutProposal>? kept = null) => new LaserPricing(job, plans, prices, kept ?? []).Run();
}

internal sealed class LaserPricing(LaserJob job, IReadOnlyList<CutPlan> plans, PriceBook prices,
    IReadOnlyList<OffcutProposal> kept)
{
    /// <summary>Sheets may cost this much more than the customer pays for them before it is worth a word.</summary>
    private const double WorthSaying = 1.1;

    private readonly List<LaserItemPrice> items = [];
    private readonly List<QuoteLine> cutting = [];
    private readonly List<QuoteLine> sheets = [];
    private readonly List<Notice> notices = [];
    private double hours;
    private bool knowsTime = true;
    private bool knowsCost = true;

    public LaserEstimate Run()
    {
        foreach (var group in job.Items.Select((item, index) => (Item: item, Index: index))
            .GroupBy(pair => pair.Item.MaterialId))
        {
            if (prices.Material(group.Key) is { } material)
                AddMaterial(material, [.. group]);
            else
                Report(NoticeLevel.Problem, $"Bảng giá chưa có vật liệu {group.Key}. Thêm vật liệu này rồi tính lại.");
        }
        ReportEngraving();
        ReportLeftovers();
        AddJobCost();
        QuoteLine[] work = [.. cutting, .. Rush()];
        return new LaserEstimate
        {
            Items = items,
            Lines = [.. work, .. sheets],
            CuttingVnd = work.Sum(line => line.AmountVnd),
            MachineHours = knowsTime ? hours : null,
            Notices = notices,
            CostIsComplete = knowsCost,
        };
    }

    private void AddMaterial(SheetMaterial material, IReadOnlyList<(LaserItem Item, int Index)> group)
    {
        var match = CutRateTable.Find(prices, material.Family, material.ThicknessMm);
        var measured = group.Select(pair => Measure(pair.Item, pair.Index, material, match?.Rate)).ToList();
        items.AddRange(measured);
        if (match is null)
            ReportNoRate(material);
        else
            AddCutting(material, match, measured);
        AddSheets(material, measured.Sum(item => item.AreaMm2 * item.Quantity));
    }

    private static LaserItemPrice Measure(LaserItem item, int index, SheetMaterial material, CutRate? rate)
    {
        var meters = item.Shape.Perimeter / 1000;
        var pierces = item.Shape.Paths.Count;
        return new LaserItemPrice
        {
            ItemIndex = index,
            Name = item.Name,
            MaterialName = material.Name,
            Quantity = Math.Max(0, item.Quantity),
            CutMeters = meters,
            Pierces = pierces,
            AreaMm2 = item.Shape.Area,
            WeightKg = material.WeightKg(item.Shape.Area),
            CuttingVnd = rate is null
                ? null
                : SheetPricing.Round(meters * rate.PerMeterVnd + pierces * rate.PerPierceVnd),
        };
    }

    private void AddCutting(SheetMaterial material, CutRateMatch match, List<LaserItemPrice> measured)
    {
        var meters = measured.Sum(item => item.CutMeters * item.Quantity);
        var pierces = measured.Sum(item => item.Pierces * item.Quantity);
        cutting.Add(new QuoteLine
        {
            Description = $"Cắt {material.Name}",
            Unit = "m",
            Quantity = ToCents(meters),
            UnitPriceVnd = match.Rate.PerMeterVnd,
            CostVnd = CuttingCost(material, match.Rate, meters, pierces),
        });
        if (match.Rate.PerPierceVnd > 0)
        {
            cutting.Add(new QuoteLine
            {
                Description = $"Đột lỗ {material.Name}",
                Unit = "lỗ",
                Quantity = pierces,
                UnitPriceVnd = match.Rate.PerPierceVnd,
            });
        }
        if (match is { Below: { } below, Above: { } above })
        {
            Report(NoticeLevel.Warning, $"Bảng giá không có {material.Name}. Đang lấy giá nằm giữa "
                + $"{PriceText.Number(below.ThicknessMm)} mm và {PriceText.Number(above.ThicknessMm)} mm: "
                + $"{VietnameseMoney.Format(match.Rate.PerMeterVnd)}/m. Xem lại trước khi gửi khách.");
        }
    }

    private long CuttingCost(SheetMaterial material, CutRate rate, double meters, int pierces)
    {
        var cost = meters * WorkCost(RateUnit.PerMeterOfCut, material.Family);
        if (CutRateTable.Seconds(rate, meters, pierces) is { } seconds)
        {
            var time = seconds / 3600 * prices.MachineTimeFactor;
            hours += time;
            cost += time * WorkCost(RateUnit.PerHour, material.Family);
        }
        else
        {
            knowsTime = false;
            knowsCost = false;
            Report(NoticeLevel.Warning, $"Chưa có tốc độ cắt {material.Name}, nên chưa tính được giờ máy và lãi.");
        }
        return WithOverhead(cost);
    }

    private double WorkCost(RateUnit unit, MaterialFamily family) =>
        prices.Work.Where(rate => rate.Unit == unit && rate.IsFor(family)).Sum(rate => (double)rate.CostVnd);

    /// <summary>Taking in the files and sorting the parts costs the same for one piece as for a hundred.</summary>
    private void AddJobCost()
    {
        var cost = prices.Work.Where(rate => rate.Unit == RateUnit.PerCuttingJob).Sum(rate => rate.CostVnd);
        if (cutting.Count > 0 && cost > 0)
            cutting[0] = cutting[0] with { CostVnd = cutting[0].CostVnd + WithOverhead(cost) };
    }

    private void AddSheets(SheetMaterial material, double areaMm2)
    {
        if (job.SheetCharge == SheetCharge.CustomerSupplied)
            return;
        var plan = plans.FirstOrDefault(plan => plan.MaterialId == material.Id);
        if (SheetPricing.PerSquareMeter(material, plan) <= 0)
        {
            Report(NoticeLevel.Problem, $"Chưa có giá tấm {material.Name}. Nhập giá ở Bảng giá.");
            return;
        }
        if (plan is { IsComplete: false })
            Report(NoticeLevel.Problem, $"Còn chi tiết {material.Name} chưa xếp được lên tấm. Thêm tấm rồi xếp lại.");
        if (job.SheetCharge == SheetCharge.WholeSheets && plan is { Sheets.Count: > 0 })
        {
            foreach (var opened in SheetPricing.Opened(material, plan))
            {
                AddSheetLine(opened.Name, "tấm", opened.Count, opened.PriceVnd,
                    (double)opened.Count * opened.PriceVnd);
            }
            return;
        }
        if (job.SheetCharge == SheetCharge.WholeSheets)
            Report(NoticeLevel.Warning, $"{material.Name} chưa xếp tấm, tạm tính theo phần dùng.");
        AddUsedArea(material, areaMm2, plan);
    }

    /// <summary>Metal sold by weight is quoted by weight; everything else by the square meter.</summary>
    private void AddUsedArea(SheetMaterial material, double areaMm2, CutPlan? plan)
    {
        var withWaste = areaMm2 * (1 + prices.WastePercent / 100);
        var name = prices.WastePercent > 0
            ? $"{material.Name}, phần dùng cộng {PriceText.Number(prices.WastePercent)}% hao hụt"
            : $"{material.Name}, phần dùng";
        var (unit, quantity, unitCost) = material.PricePerKgVnd > 0 && material.Density > 0
            ? ("kg", material.WeightKg(withWaste), (double)material.PricePerKgVnd)
            : ("m²", SheetPricing.ToSquareMeters(withWaste), SheetPricing.PerSquareMeter(material, plan));
        var opened = plan is { Sheets.Count: > 0 } ? OpenedCost(material, plan) : (long?)null;
        AddSheetLine(name, unit, quantity, unitCost, opened ?? quantity * unitCost);
        if (opened is { } cost && cost > WorthSaying * sheets[^1].AmountVnd)
        {
            Report(NoticeLevel.Warning, $"{material.Name}: tấm phải mở, trừ phần cất lại kho, tốn "
                + $"{VietnameseMoney.Format(cost)}, khách chỉ trả {VietnameseMoney.Format(sheets[^1].AmountVnd)}. "
                + "Tính nguyên tấm hoặc tăng hao hụt.");
        }
    }

    /// <summary>What the sheets really cost: those opened, less the leftovers worth keeping.</summary>
    private long OpenedCost(SheetMaterial material, CutPlan plan) => Math.Max(0,
        SheetPricing.Opened(material, plan).Sum(opened => opened.Count * opened.PriceVnd)
        - kept.Where(piece => piece.MaterialId == material.Id).Sum(piece => piece.ValueVnd));

    private void AddSheetLine(string name, string unit, double quantity, double unitCost, double cost) =>
        sheets.Add(new QuoteLine
        {
            Description = name,
            Unit = unit,
            Quantity = ToCents(quantity),
            UnitPriceVnd = SheetPricing.Round(unitCost * (1 + prices.MaterialMarkupPercent / 100)),
            CostVnd = SheetPricing.Round(cost),
        });

    private IEnumerable<QuoteLine> Rush()
    {
        if (!job.Rush || prices.RushPercent <= 0)
            yield break;
        yield return new QuoteLine
        {
            Description = $"Lấy gấp, thêm {PriceText.Number(prices.RushPercent)}% tiền cắt",
            Unit = "đơn",
            UnitPriceVnd = SheetPricing.Round(cutting.Sum(line => line.AmountVnd) * prices.RushPercent / 100),
        };
    }

    private void ReportNoRate(SheetMaterial material)
    {
        var tiers = CutRateTable.Tiers(prices, material.Family);
        var family = PriceText.Name(material.Family);
        var range = tiers.Count == 0
            ? $"Bảng giá cắt chưa có {family}."
            : $"Bảng giá cắt {family} chỉ có từ {PriceText.Number(tiers[0].ThicknessMm)} đến "
                + $"{PriceText.Number(tiers[^1].ThicknessMm)} mm.";
        knowsTime = false;
        knowsCost = false;
        Report(NoticeLevel.Problem, $"Chưa có giá cắt {material.Name}. {range} Nhập thêm độ dày này ở Bảng giá.");
    }

    private void ReportEngraving()
    {
        var meters = job.Items.Sum(item => item.Quantity * item.Marks.Sum(LengthMm)) / 1000;
        if (meters > 0)
        {
            Report(NoticeLevel.Warning,
                $"Có {PriceText.Number(meters)} m đường khắc chưa tính tiền. Thêm một dòng giá khắc nếu cần.");
        }
    }

    /// <summary>The customer has paid for the whole sheet, so what is left of it is worth a word, not a profit.</summary>
    private void ReportLeftovers()
    {
        var worth = kept.Sum(piece => piece.ValueVnd);
        if (job.SheetCharge == SheetCharge.WholeSheets && worth > 0)
        {
            Report(NoticeLevel.Info, $"Khách đã trả nguyên tấm, nên tấm thừa cất kho, trị giá "
                + $"{VietnameseMoney.Format(worth)}, là phần xưởng được thêm, chưa cộng vào lãi.");
        }
    }

    private static double LengthMm(MarkPath mark)
    {
        var length = Shapes.Region.PathLength(mark.Points);
        if (mark.Closed || mark.Points.Count < 2)
            return length;
        var (first, last) = (mark.Points[0], mark.Points[^1]);
        return length - Math.Sqrt((first.x - last.x) * (first.x - last.x) + (first.y - last.y) * (first.y - last.y));
    }

    private long WithOverhead(double cost) => SheetPricing.Round(cost * (1 + prices.OverheadPercent / 100));

    /// <summary>
    /// Two decimals, so the customer can multiply the line out and get the same amount. A piece too small for
    /// that counts as 0.01: nothing is given away.
    /// </summary>
    private static double ToCents(double quantity) =>
        quantity > 0 ? Math.Max(0.01, Math.Round(quantity, 2, MidpointRounding.AwayFromZero)) : 0;

    private void Report(NoticeLevel level, string text) => notices.Add(new Notice(level, text));
}
