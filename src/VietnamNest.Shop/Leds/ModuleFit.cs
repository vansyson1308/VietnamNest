using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Leds;

/// <summary>The sizes that decide where modules fit in one piece.</summary>
internal readonly record struct ModuleFit(
    double Length, double Width, double Gap, double Pitch, double Clearance, double TightClearance)
{
    /// <summary>No two centers come closer than this share of the pitch.</summary>
    public const double ClosestShare = 0.55;

    /// <summary>No point of a face lies further than this share of the pitch from a module.</summary>
    public const double FurthestShare = 0.8;

    /// <summary>From the first to the last of a module's three LEDs, as a share of its length.</summary>
    public const double LedSpanShare = 2.0 / 3;

    /// <summary>As <see cref="LedRules.RowWidthMm"/>.</summary>
    public required double RowWidth { get; init; }

    /// <summary>The narrowest straight stroke a module can lie in.</summary>
    public double NarrowestStroke => Width + 2 * Math.Min(Clearance, TightClearance);

    public static ModuleFit For(LedModule module, double pitch, double clearance, double tightClearance, LedRules rules)
        => new(module.LengthMm, module.WidthMm, rules.GapMm, pitch, clearance, tightClearance)
        {
            RowWidth = rules.RowWidthMm,
        };

    /// <summary>
    /// The same module seen from a letter drawn smaller: a letter made k times as big holds what this
    /// letter holds of modules k times as small.
    /// </summary>
    public ModuleFit Shrink(double k) =>
        new(Length / k, Width / k, Gap / k, Pitch / k, Clearance / k, TightClearance / k) { RowWidth = RowWidth / k };
}
