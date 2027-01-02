using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Pricing;

/// <summary>Takes a sign apart into what the shop has to buy and do. Plans cover every copy of the sign.</summary>
internal sealed class SignCosting(SignBuild build, IReadOnlyList<CutPlan> plans, PriceBook prices, SheetCharge charge,
    IReadOnlyDictionary<string, IReadOnlyList<CostLine>>? sheetLines = null)
{
    private const double SameHeightMm = 0.5;
    private const double SmallestFramedM2 = 1;

    private readonly int copies = Math.Max(1, build.Spec.Quantity);
    private readonly List<CostLine> lines = [];
    private readonly List<Notice> notices = [];

    public SignCost Run()
    {
        AddSheets();
        AddReturns();
        AddLeds();
        AddWork();
        NoteFrame();
        return new SignCost { Lines = lines, Notices = notices, OverheadPercent = prices.OverheadPercent };
    }

    /// <summary>The price of a panel includes its steel frame; the cost does only with a rate for it.</summary>
    private void NoteFrame()
    {
        if (prices.Work.Any(rate => rate.Unit == RateUnit.PerPanelSquareMeter && rate.CostVnd > 0
            && rate.IsFor(build.Spec.Construction.Id)))
            return;
        var panel = build.Artwork.Glyphs.Count == 0 ? null
            : build.Spec.Construction.IsPanel ? BackgroundPanel.SizeOf(build.Spec, build.Artwork) : build.Spec.Panel;
        if (panel is not null && SheetPricing.ToSquareMeters(panel.WidthMm * panel.HeightMm) >= SmallestFramedM2)
        {
            notices.Add(new Notice(NoticeLevel.Info,
                "Giá vốn chưa có khung sắt đỡ tấm nền, nên lãi thật thấp hơn số đang hiện."));
        }
    }

    private void AddSheets()
    {
        if (charge == SheetCharge.CustomerSupplied)
            return;
        foreach (var group in build.Parts.GroupBy(part => part.MaterialId))
        {
            if (prices.Material(group.Key) is not { } material)
            {
                Warn($"Bảng giá chưa có vật liệu {group.Key}. Thêm vật liệu này rồi tính lại.");
                continue;
            }
            if (sheetLines is not null && sheetLines.TryGetValue(material.Id, out var settled))
            {
                lines.AddRange(settled);
                WarnWhenShort(material, PlanOf(material));
                continue;
            }
            var area = group.Sum(part => part.Shape.Area * part.Quantity) * copies;
            AddSheets(material, area);
        }
    }

    private void AddSheets(SheetMaterial material, double areaMm2)
    {
        var plan = PlanOf(material);
        if (SheetPricing.PerSquareMeter(material, plan) <= 0)
        {
            Warn($"Chưa có giá tấm {material.Name}. Nhập giá ở Bảng giá.");
            return;
        }
        if (charge == SheetCharge.WholeSheets && plan is { Sheets.Count: > 0 })
        {
            foreach (var opened in SheetPricing.Opened(material, plan))
                lines.Add(new CostLine(CostGroup.Sheet, opened.Name, "tấm", opened.Count, opened.PriceVnd));
            WarnWhenShort(material, plan);
            return;
        }
        if (charge == SheetCharge.WholeSheets)
            notices.Add(new Notice(NoticeLevel.Info, $"{material.Name} chưa xếp tấm, tạm tính theo phần dùng."));
        AddUsedArea(CostGroup.Sheet, material, areaMm2, plan);
    }

    /// <summary>All sheets of a material, whatever their colors: they cost the same.</summary>
    private CutPlan? PlanOf(SheetMaterial material)
    {
        var same = plans.Where(plan => plan.MaterialId == material.Id).ToList();
        return same.Count < 2 ? same.FirstOrDefault() : new CutPlan(material.Id,
            same.SelectMany(plan => plan.Sheets).ToList(), same.SelectMany(plan => plan.Unplaced).ToList());
    }

    private void WarnWhenShort(SheetMaterial material, CutPlan? plan)
    {
        if (plan is { IsComplete: false })
            Warn($"Còn chi tiết {material.Name} chưa xếp được lên tấm, tiền tấm đang thiếu.");
    }

    private void AddUsedArea(CostGroup group, SheetMaterial material, double areaMm2, CutPlan? plan = null)
    {
        var withWaste = SheetPricing.ToSquareMeters(areaMm2) * (1 + prices.WastePercent / 100);
        var name = prices.WastePercent > 0
            ? $"{material.Name}, cộng {PriceText.Number(prices.WastePercent)}% hao hụt"
            : material.Name;
        lines.Add(new CostLine(group, name, "m²", withWaste,
            SheetPricing.Round(SheetPricing.PerSquareMeter(material, plan))));
    }

    private void AddReturns()
    {
        if (build.Returns.Count == 0 || build.Spec.Construction.ReturnMaterialId is not { } id)
            return;
        if (prices.Returns.FirstOrDefault(item => item.Id == id) is not { } sides)
            Warn($"Bảng giá chưa có loại thành {id}. Thêm loại thành này rồi tính lại.");
        else if (sides.SheetMaterialId is { } sheetId)
            AddReturnsFromSheet(sheetId);
        else
            AddReturnsFromCoil(sides);
    }

    /// <summary>Strips cut from a sheet are paid for with the sheets when the build lists them as parts.</summary>
    private void AddReturnsFromSheet(string sheetId)
    {
        var area = build.Returns.Sum(strip => strip.LengthMm * strip.HeightMm);
        var stripParts = build.Parts.Where(part => part.MaterialId == sheetId && IsStrip(part));
        if (charge == SheetCharge.CustomerSupplied
            || stripParts.Sum(part => part.Shape.Area * part.Quantity) >= area / 2)
            return;
        if (prices.Material(sheetId) is { } material && SheetPricing.PerSquareMeter(material) > 0)
            AddUsedArea(CostGroup.Return, material with { Name = $"Thành cắt từ {material.Name}" }, area * copies);
        else
            Warn($"Chưa có giá tấm {sheetId} để cắt thành chữ. Nhập giá ở Bảng giá.");
    }

    private bool IsStrip(CutPart part) => part.Shape.Paths is [{ Count: 4 }]
        && build.Returns.Any(strip => Math.Abs(part.Shape.Height - strip.HeightMm) < SameHeightMm
            || Math.Abs(part.Shape.Width - strip.HeightMm) < SameHeightMm);

    private void AddReturnsFromCoil(ReturnMaterial sides)
    {
        foreach (var group in build.Returns.GroupBy(strip => strip.HeightMm))
        {
            var coil = sides.Heights.OrderBy(height => height.HeightMm)
                .FirstOrDefault(height => height.HeightMm >= group.Key - SameHeightMm);
            if (coil is null)
            {
                Warn($"{sides.Name} chưa có giá cho thành cao {PriceText.Number(group.Key)} mm.");
                continue;
            }
            lines.Add(new CostLine(CostGroup.Return, $"{sides.Name}, cao {PriceText.Number(coil.HeightMm)} mm", "m",
                group.Sum(strip => strip.LengthMm) / 1000 * copies, coil.PricePerMeterVnd));
        }
    }

    private void AddLeds()
    {
        if (build.Leds is not { } leds)
            return;
        if (prices.LedModules.FirstOrDefault(module => module.Id == leds.ModuleId) is { } module)
            lines.Add(new CostLine(CostGroup.Led, module.Name, "cái", leds.Positions.Count * copies, module.PriceVnd));
        else
            Warn($"Bảng giá chưa có module LED {leds.ModuleId}.");
        foreach (var (id, count) in leds.PowerSupplies)
        {
            if (prices.PowerSupplies.FirstOrDefault(supply => supply.Id == id) is { } supply)
                lines.Add(new CostLine(CostGroup.Power, supply.Name, "bộ", count * copies, supply.PriceVnd));
            else
                Warn($"Bảng giá chưa có bộ nguồn {id}.");
        }
    }

    private void AddWork()
    {
        foreach (var rate in prices.Work.Where(rate => rate.IsFor(build.Spec.Construction.Id)))
        {
            var quantity = QuantityOf(rate);
            if (quantity > 0)
                lines.Add(new CostLine(CostGroup.Work, rate.Name, PriceText.Name(rate.Unit), quantity, rate.CostVnd));
        }
    }

    private double QuantityOf(WorkRate rate) => rate.Unit == RateUnit.PerDesign ? 1 : copies * rate.Unit switch
    {
        RateUnit.PerPanelSquareMeter => PanelSquareMeters(),
        RateUnit.PerLetter => SignLetters.Count(build.Artwork),
        RateUnit.PerMeterOfCut => PartsFor(rate).Sum(part => part.Shape.Perimeter * part.Quantity) / 1000,
        RateUnit.PerMeterOfReturn => build.ReturnLengthMm / 1000,
        RateUnit.PerSquareMeter => SheetPricing.ToSquareMeters(build.Artwork.WidthMm * build.Artwork.HeightMm),
        RateUnit.PerLedModule => build.Leds?.Positions.Count ?? 0,
        RateUnit.PerSign => 1,
        RateUnit.PerHour => MachineHours(PartsFor(rate)),
        _ => 0,
    };

    private double PanelSquareMeters()
    {
        if (build.Artwork.Glyphs.Count == 0 || (build.Spec.Panel is null && !build.Spec.Construction.IsPanel))
            return 0;
        var panel = BackgroundPanel.SizeOf(build.Spec, build.Artwork);
        return SheetPricing.ToSquareMeters(panel.WidthMm * panel.HeightMm);
    }

    private IEnumerable<CutPart> PartsFor(WorkRate rate) => build.Parts.Where(part =>
        rate.Families.Count == 0 || prices.Material(part.MaterialId) is { } material && rate.IsFor(material.Family));

    private double MachineHours(IEnumerable<CutPart> parts)
    {
        var seconds = 0.0;
        foreach (var group in parts.GroupBy(part => part.MaterialId))
        {
            if (prices.Material(group.Key) is not { } material)
                continue;
            var meters = group.Sum(part => part.Shape.Perimeter * part.Quantity) / 1000;
            var pierces = group.Sum(part => part.Shape.Paths.Count * part.Quantity);
            var match = CutRateTable.Find(prices, material.Family, material.ThicknessMm);
            if (match is not null && CutRateTable.Seconds(match.Rate, meters, pierces) is { } time)
                seconds += time;
            else
                Warn($"Chưa có tốc độ cắt {material.Name}, giờ máy đang thiếu. Nhập ở Bảng giá, trang Giá cắt.");
        }
        return seconds / 3600 * prices.MachineTimeFactor;
    }

    private void Warn(string text)
    {
        if (notices.All(notice => notice.Text != text))
            notices.Add(new Notice(NoticeLevel.Warning, text));
    }
}
