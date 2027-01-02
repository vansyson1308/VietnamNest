using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Cutting.Export;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Workflows;

/// <summary>
/// One sign worked out without laying its parts on sheets: quick enough to run while the shop types.
/// Sheet cost in <see cref="Estimate"/> is by area plus waste until a <see cref="JobLayout"/> exists.
/// </summary>
public sealed record SignDraft(SignSpec Spec, SignBuild Build, SignEstimate Estimate)
{
    /// <summary>Everything to tell the shop: missing letters, thin strokes, prices not set.</summary>
    public IReadOnlyList<Notice> Notices { get; init; } = [];
}

/// <summary>The sheets for a whole order, every material, with each sign priced on them.</summary>
public sealed record JobLayout
{
    public IReadOnlyList<CutPlan> Plans { get; init; } = [];
    public IReadOnlyList<SignDraft> Signs { get; init; } = [];
    public LaserEstimate? Laser { get; init; }
    public IReadOnlyList<OffcutProposal> Offcuts { get; init; } = [];
    public IReadOnlyList<Notice> Notices { get; init; } = [];
}

/// <summary>What the worker at the machine gets for one material: which format, settings and folder.</summary>
public sealed record MachineChoice(string MaterialId, string FormatId, ExportSettings Settings)
{
    /// <summary>The <see cref="CutPlan.Color"/> of the sheets: each color has files of its own.</summary>
    public string Color { get; init; } = "";
}
