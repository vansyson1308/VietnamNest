using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Signs.Strokes;

namespace VietnamNest.Shop.Leds;

/// <summary>One closed space to light: a letter, or one loose piece of it, in sign coordinates.</summary>
/// <param name="Glyph">The letter it belongs to, as an index into <see cref="SignArtwork.Glyphs"/>.</param>
/// <param name="WallMm">Thickness of the sides standing just inside the outline.</param>
public sealed record LedArea(int Glyph, Region Shape, double WallMm);

/// <summary>A point that lies too far from every module, with the area it is in.</summary>
public sealed record DarkPoint(int Area, double X, double Y);

/// <summary>A finished layout and what it could not light.</summary>
/// <param name="ModulesInArea">How many modules each area holds, in the order the areas were given.</param>
public sealed record LedPlan(LedLayout Layout, IReadOnlyList<int> ModulesInArea, IReadOnlyList<DarkPoint> Dark);

/// <summary>
/// Places LED modules so the face lights evenly: every point at most 0.8 of the pitch from a module, no two
/// modules closer than 0.55 of it, and none touching the sides.
/// </summary>
public static class LedPlanner
{
    /// <summary>A module may come this close to the sides where a stroke is too narrow for the usual gap.</summary>
    public const double TightGapMm = 1;

    public static LedPlan Plan(IReadOnlyList<LedArea> areas, LedModule module, double pitchMm,
        IReadOnlyList<PowerSupply> supplies, string? powerSupplyId = null, LedRules? rules = null)
    {
        rules ??= new LedRules();
        var placements = new ModulePlacement[areas.Count];
        Parallel.For(0, areas.Count, i =>
        {
            var fit = FitFor(module, pitchMm, areas[i].WallMm, rules);
            placements[i] = areas[i].Shape.IsEmpty
                ? ModulePlacement.None
                : ModulePlacer.Place(new StrokeMap(areas[i].Shape, StepFor(pitchMm)), fit);
        });
        return Assemble(areas.Select((area, i) => new LitArea(area.Glyph, area.Shape, placements[i], 0, 0)).ToList(),
            module, pitchMm, supplies, powerSupplyId, rules);
    }

    internal static LedPlan Assemble(IReadOnlyList<LitArea> areas, LedModule module, double pitch,
        IReadOnlyList<PowerSupply> supplies, string? powerSupplyId, LedRules rules)
    {
        var (positions, runs) = LedWiring.Order(areas, module.MaxPerRun, rules.LongestJumpMm);
        var watts = positions.Count * module.Watts;
        var layout = new LedLayout
        {
            ModuleId = module.Id,
            PitchMm = pitch,
            Positions = positions,
            Watts = watts,
            DesignWatts = watts * rules.PowerReserve,
            PowerSupplies = PowerPicker.Pick(watts * rules.PowerReserve, supplies, powerSupplyId),
            RunCount = runs,
        };
        var dark = areas.SelectMany((area, i) => area.Placement.DarkPoints
            .Select(point => new DarkPoint(i, point.X + area.X, point.Y + area.Y)));
        return new LedPlan(layout, areas.Select(area => area.Placement.Modules.Count).ToList(), dark.ToList());
    }

    internal static ModuleFit FitFor(LedModule module, double pitch, double wall, LedRules rules) =>
        ModuleFit.For(module, pitch, Math.Max(rules.EdgeClearanceMm, wall + TightGapMm), wall + TightGapMm, rules);

    /// <summary>The grid a piece is read on: fine enough for the pitch and any stroke that holds a module.</summary>
    internal static double StepFor(double pitch) => Math.Min(pitch / 10, 6);
}

/// <summary>An area with its modules. The placement may be shared by equal letters, so it is moved by (X, Y).</summary>
internal sealed record LitArea(int Glyph, Region Shape, ModulePlacement Placement, double X, double Y);
