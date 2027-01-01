using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Leds;

/// <summary>How a shop lays LED modules. The defaults come from Vietnamese sign shops and LED suppliers.</summary>
public sealed record LedRules
{
    /// <summary>Load kept in reserve: 1.25 asks for a quarter more than the modules draw.</summary>
    public double PowerReserve { get; init; } = 1.25;

    /// <summary>A module keeps this far from the edge wherever there is room.</summary>
    public double EdgeClearanceMm { get; init; } = 8;

    /// <summary>Free space between two module bodies, for the wire.</summary>
    public double GapMm { get; init; } = 4;

    /// <summary>A stroke up to two of these wide takes one row of modules; each further one takes another.</summary>
    public double RowWidthMm { get; init; } = 50;

    /// <summary>The smallest and largest spacing a depth can ask for.</summary>
    public double SmallestPitchMm { get; init; } = 40;
    public double LargestPitchMm { get; init; } = 200;

    /// <summary>One wire run goes on to the next letter only when it is at most this far away.</summary>
    public double LongestJumpMm { get; init; } = 300;

    /// <summary>
    /// The usual spacing: as far apart as the sides are deep, and never so close that modules in one row
    /// would overlap.
    /// </summary>
    public double PitchFor(double depthMm, LedModule module) =>
        Math.Max(Math.Clamp(depthMm, SmallestPitchMm, LargestPitchMm), SmallestPitchFor(module));

    /// <summary>Two modules end to end, rounded up to a whole 5 mm.</summary>
    public double SmallestPitchFor(LedModule module) =>
        Math.Ceiling(Math.Round((module.LengthMm + GapMm) / 5, 6)) * 5;
}
