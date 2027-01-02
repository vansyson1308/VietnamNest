namespace VietnamNest.Shop.Cutting;

/// <summary>How the layout may turn a piece that allows it.</summary>
public enum PartTurning
{
    /// <summary>Any angle.</summary>
    Any,

    /// <summary>A quarter, half or three-quarter turn.</summary>
    QuarterTurns,

    /// <summary>As drawn.</summary>
    None,
}

/// <summary>What a layout must keep to, and how long it may look for a better one.</summary>
public sealed record NestSettings
{
    /// <summary>Least distance between two pieces.</summary>
    public double PartGapMm { get; init; } = 3;

    /// <summary>Least distance between a piece and the edge of its sheet.</summary>
    public double EdgeMarginMm { get; init; } = 10;

    /// <summary>The router bit, or zero for a laser. Gap and margin are never less than it.</summary>
    public double ToolDiameterMm { get; init; }

    public PartTurning Turning { get; init; }

    /// <summary>Longest time for one material.</summary>
    public TimeSpan TimeLimit { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>Stops before the time limit once no better layout has turned up for a while.</summary>
    public bool StopWhenSettled { get; init; } = true;

    /// <summary>How long "a while" is at least, for <see cref="StopWhenSettled"/>.</summary>
    public TimeSpan SettleTime { get; init; } = TimeSpan.FromSeconds(6);

    /// <summary>Fills offcuts from the shelf before a new sheet is opened.</summary>
    public bool OffcutsFirst { get; init; } = true;

    /// <summary>
    /// An offcut that would hold less than this share of its area goes back on the shelf when a new
    /// sheet is opened anyway.
    /// </summary>
    public double MinimumOffcutUsage { get; init; } = 0.1;

    public double EffectiveGapMm => Math.Max(PartGapMm, ToolDiameterMm);
    public double EffectiveMarginMm => Math.Max(EdgeMarginMm, ToolDiameterMm);

    /// <summary>A starting point for a laser: a gap of the sheet's thickness, at least 2 mm.</summary>
    public static NestSettings ForLaser(double thicknessMm) => new()
    {
        PartGapMm = Math.Max(2, thicknessMm),
        EdgeMarginMm = 10,
    };

    /// <summary>A starting point for a router: a gap 2 mm wider than the bit, with room for clamps.</summary>
    public static NestSettings ForRouter(double toolDiameterMm) => new()
    {
        ToolDiameterMm = toolDiameterMm,
        PartGapMm = toolDiameterMm + 2,
        EdgeMarginMm = 15,
    };
}

/// <summary>A better layout was found. Text is ready to show.</summary>
public sealed record NestProgressNote(string MaterialId, int SheetCount, TimeSpan Elapsed, string Text);
