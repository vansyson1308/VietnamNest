using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Pricing;

public enum CostGroup
{
    Sheet,
    Return,
    Led,
    Power,
    Work,

    /// <summary>A negative amount: leftovers of the sheets that go back on the shelf.</summary>
    Offcut,
}

/// <summary>One thing the shop pays for.</summary>
public sealed record CostLine(CostGroup Group, string Name, string Unit, double Quantity, long UnitCostVnd)
{
    public long AmountVnd => SheetPricing.Round(Quantity * UnitCostVnd);
}

/// <summary>What every copy of a sign costs the shop, line by line.</summary>
public sealed record SignCost
{
    public IReadOnlyList<CostLine> Lines { get; init; } = [];

    /// <summary>Taken from labor and machine time only, see <see cref="PriceBook.OverheadPercent"/>.</summary>
    public double OverheadPercent { get; init; }

    /// <summary>What could not be priced. The total is too low while there are any.</summary>
    public IReadOnlyList<Notice> Notices { get; init; } = [];

    public long DirectVnd => Lines.Sum(line => line.AmountVnd);
    public long WorkVnd => Lines.Where(line => line.Group == CostGroup.Work).Sum(line => line.AmountVnd);
    public long OverheadVnd => SheetPricing.Round(WorkVnd * OverheadPercent / 100);
    public long TotalVnd => DirectVnd + OverheadVnd;
    public bool IsComplete => Notices.All(notice => notice.Level == NoticeLevel.Info);
}

/// <summary>The ways shops price a sign. They disagree, which is why they are shown side by side.</summary>
public enum PriceMethod
{
    SquareMeter,
    Centimeter,
    Letter,
    DevelopedArea,
    CostPlusMargin,

    /// <summary>An amount the shop typed in, or agreed on earlier.</summary>
    Own,
}

public enum PriceVerdict
{
    Good,
    BelowTarget,
    Loss,
}

/// <summary>One way of pricing a sign, next to what the sign costs.</summary>
public sealed record SellingPrice
{
    public required PriceMethod Method { get; init; }
    public required string Name { get; init; }

    /// <summary>How the amount came about, in one line.</summary>
    public required string Explanation { get; init; }

    /// <summary>For one copy of the sign.</summary>
    public required long UnitVnd { get; init; }

    public int Copies { get; init; } = 1;

    /// <summary>For every copy.</summary>
    public required long CostVnd { get; init; }

    public double TargetMarginPercent { get; init; }

    /// <summary>False when the cost misses something, so the real margin is smaller.</summary>
    public bool CostIsComplete { get; init; } = true;

    public long AmountVnd => UnitVnd * Copies;
    public long ProfitVnd => AmountVnd - CostVnd;

    /// <summary>Profit as a share of the price, 0 to 1.</summary>
    public double Margin => AmountVnd == 0 ? 0 : (double)ProfitVnd / AmountVnd;

    public PriceVerdict Verdict => ProfitVnd < 0
        ? PriceVerdict.Loss
        : Margin * 100 < TargetMarginPercent - 1e-9 ? PriceVerdict.BelowTarget : PriceVerdict.Good;

    /// <summary>"Lãi 320.000 đ (28%), dưới mức 30%".</summary>
    public string VerdictText
    {
        get
        {
            var percent = PriceText.Number(Math.Abs(Margin) * 100, 0);

            // 29.6% must not read as "30%, below 30%".
            if (Verdict == PriceVerdict.BelowTarget && percent == PriceText.Number(TargetMarginPercent, 0))
                percent = PriceText.Number(Math.Floor(Margin * 1000) / 10, 1);
            return Verdict switch
            {
                PriceVerdict.Loss => $"Lỗ {VietnameseMoney.Format(-ProfitVnd)}",
                PriceVerdict.BelowTarget => $"Lãi {VietnameseMoney.Format(ProfitVnd)} ({percent}%), "
                    + $"dưới mức {PriceText.Number(TargetMarginPercent)}%",
                _ => $"Lãi {VietnameseMoney.Format(ProfitVnd)} ({percent}%)",
            };
        }
    }
}

/// <summary>A sign's cost and every price the shop's list gives for it.</summary>
public sealed record SignEstimate(SignCost Cost, IReadOnlyList<SellingPrice> Prices, IReadOnlyList<Notice> Notices);
