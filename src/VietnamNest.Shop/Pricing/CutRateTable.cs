namespace VietnamNest.Shop.Pricing;

/// <summary>A rate for a thickness, and the two tiers it lies between when it is not in the table.</summary>
public sealed record CutRateMatch(CutRate Rate, CutRate? Below, CutRate? Above)
{
    public bool IsInterpolated => Below is not null;
}

/// <summary>Looks up cutting prices. Never guesses beyond the thinnest and thickest tier the shop entered.</summary>
public static class CutRateTable
{
    private const double SameThicknessMm = 0.001;

    public static CutRateMatch? Find(PriceBook prices, MaterialFamily family, double thicknessMm)
    {
        var tiers = Tiers(prices, family);
        var exact = tiers.FirstOrDefault(tier => Math.Abs(tier.ThicknessMm - thicknessMm) <= SameThicknessMm);
        if (exact is not null)
            return new CutRateMatch(exact, null, null);
        var below = tiers.LastOrDefault(tier => tier.ThicknessMm < thicknessMm);
        var above = tiers.FirstOrDefault(tier => tier.ThicknessMm > thicknessMm);
        return below is null || above is null
            ? null
            : new CutRateMatch(Between(below, above, thicknessMm), below, above);
    }

    /// <summary>The tiers that price a family, thinnest first.</summary>
    public static IReadOnlyList<CutRate> Tiers(PriceBook prices, MaterialFamily family)
    {
        var tiers = prices.CutRates.Where(rate => rate.Family == family).OrderBy(rate => rate.ThicknessMm).ToList();
        return tiers.Count == 0 && PricedAs(family) is { } other ? Tiers(prices, other) : tiers;
    }

    /// <summary>The time to cut a length, without the allowance for rapids; null when no speed is known.</summary>
    public static double? Seconds(CutRate rate, double meters, int pierces) => rate.MetersPerMinute <= 0
        ? null
        : meters / rate.MetersPerMinute * 60 + pierces * rate.PierceSeconds;

    /// <summary>The family whose prices stand in when a shop keeps no separate ones.</summary>
    private static MaterialFamily? PricedAs(MaterialFamily family) => family switch
    {
        MaterialFamily.AcrylicMirror => MaterialFamily.Acrylic,
        MaterialFamily.StainlessMirror => MaterialFamily.Stainless,
        MaterialFamily.Galvanized => MaterialFamily.Steel,
        _ => null,
    };

    private static CutRate Between(CutRate below, CutRate above, double thicknessMm)
    {
        var share = (thicknessMm - below.ThicknessMm) / (above.ThicknessMm - below.ThicknessMm);
        var knowsSpeed = below.MetersPerMinute > 0 && above.MetersPerMinute > 0;
        return below with
        {
            ThicknessMm = thicknessMm,
            PerMeterVnd = Dong(below.PerMeterVnd, above.PerMeterVnd),
            PerPierceVnd = Dong(below.PerPierceVnd, above.PerPierceVnd),
            MetersPerMinute = knowsSpeed ? Mix(below.MetersPerMinute, above.MetersPerMinute) : 0,
            PierceSeconds = Mix(below.PierceSeconds, above.PierceSeconds),
        };

        double Mix(double from, double to) => from + (to - from) * share;
        long Dong(long from, long to) => (long)Math.Round(Mix(from, to), MidpointRounding.AwayFromZero);
    }
}
