using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using OpenNest.Clamps;
using OpenNest.Geometry;

namespace OpenNest.Engine.Jobs;

/// <summary>
/// Solves a job in millimeters as the same job in inches. The engines' search steps and margins
/// are fixed lengths chosen for inches: taken as millimeters they try 25 times as many positions
/// along each edge. The answer is checked in millimeters; one that fails, and a job with an
/// outlined sheet or clamps that move, is solved as it is.
/// </summary>
public sealed class MillimeterNesting(INestingEngine inner) : INestingEngine
{
    internal const double MillimetersPerInch = 25.4;

    /// <summary>The named engine for a nest in <paramref name="units"/>.</summary>
    public static INestingEngine Engine(string name, Units units)
    {
        var engine = NestingEngineRegistry.Create(name);
        return units == Units.Millimeters ? new MillimeterNesting(engine) : engine;
    }

    public NestJobResult Solve(NestJob job, IProgress<NestJobProgress> progress = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (job.Plates.Any(plate => plate.Outline != null || plate.ClampRail != null))
            return inner.Solve(job, progress, token);
        var result = InMillimeters(inner.Solve(InInches(job), Converted(progress, job), token), job);
        return NestLayoutCheck.Violations(job, result).Count == 0 ? result : inner.Solve(job, progress, token);
    }

    internal static NestJob InInches(NestJob job) => new(
        job.Parts.Select(part => new NestJobPart(part.Id, part.Geometry.Scaled(1 / MillimetersPerInch), part.Quantity,
            part.Priority, part.Rotation)
        { AllowCommonLine = part.AllowCommonLine }),
        job.Plates.Select(InInches),
        InInches(job.Options));

    private static NestPlateStock InInches(NestPlateStock plate)
    {
        var edge = plate.EdgeSpacing;
        return new(plate.Id,
            new Size(plate.Size.Width / MillimetersPerInch, plate.Size.Length / MillimetersPerInch),
            plate.Quantity,
            plate.PartSpacing / MillimetersPerInch,
            new Spacing(edge.Left / MillimetersPerInch, edge.Bottom / MillimetersPerInch,
                edge.Right / MillimetersPerInch, edge.Top / MillimetersPerInch),
            plate.Quadrant,
            plate.Cost,
            plate.SheetClampZones.Select(InInches).ToList());
    }

    private static ClampZone InInches(ClampZone zone) => new(zone.Id, new Box(
        zone.Bounds.X / MillimetersPerInch, zone.Bounds.Y / MillimetersPerInch,
        zone.Bounds.Length / MillimetersPerInch, zone.Bounds.Width / MillimetersPerInch));

    private static NestJobOptions InInches(NestJobOptions options) => new(
        options.PlacementStrategy, options.MaxPlates, options.SalvageRate,
        options.MinimumSalvageDimension / MillimetersPerInch, options.SearchUntilCancelled, options.OffcutCut)
    {
        CommonLineUsage = options.CommonLineUsage,
        CommonLineKerf = options.CommonLineKerf / MillimetersPerInch,
        PartOrientation = options.PartOrientation,
    };

    private static NestJobResult InMillimeters(NestJobResult result, NestJob job)
    {
        var stock = job.Plates.ToDictionary(plate => plate.Id, StringComparer.Ordinal);
        var plates = result.Plates.Select(plate => new NestJobPlateResult(
            plate.PlateIndex,
            stock[plate.StockId],
            plate.Placements.Select(pose => pose with { X = pose.X * MillimetersPerInch, Y = pose.Y * MillimetersPerInch }),
            plate.CommonLines.Select(line => new NestJobCommonLine(job.Options.CommonLineKerf, line.Placements))));
        return new(result.Status, result.StopReason, plates, result.Fulfillment, result.StockUsage);
    }

    private static IProgress<NestJobProgress> Converted(IProgress<NestJobProgress> progress, NestJob job) =>
        progress == null ? null : new PlanProgress(progress, job);

    // An engine's own progress detail draws parts in inches, so only the counts and plans pass.
    private sealed class PlanProgress(IProgress<NestJobProgress> progress, NestJob job) : IProgress<NestJobProgress>
    {
        public void Report(NestJobProgress value) => progress.Report(value with
        {
            LegacyProgress = null,
            Plan = value.Plan == null ? null : InMillimeters(value.Plan, job),
        });
    }
}
