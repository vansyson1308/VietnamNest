using VietnamNest.Shop.Leds;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs.Strokes;

namespace VietnamNest.Shop.Signs;

/// <summary>One distinct piece measured against the chosen construction.</summary>
internal sealed class PieceReading
{
    // The grid sees strokes down to half the narrowest one allowed.
    private const double StepsAcrossLeast = 5;
    private const int MostAttempts = 12;

    private Func<double, bool> isLitAt = _ => true;
    private Func<double, double?> litFrom = height => height;

    private PieceReading(PieceGroup group, StrokeMap map) => (Group, Map) = (group, map);

    public PieceGroup Group { get; }
    public StrokeMap Map { get; }

    /// <summary>Where LED modules go; null in a sign without LEDs inside the letters.</summary>
    public ModulePlacement? Modules { get; private init; }

    public double NarrowestStrokeMm { get; private init; }

    /// <summary>The smallest height at which the strokes are wide enough.</summary>
    public double StrokeHeightMm { get; private init; }

    /// <summary>The smallest height at which modules light the whole piece; null when none does.</summary>
    public double? LitHeightMm { get; private init; }

    public bool IsTooNarrow { get; private init; }

    public double? SmallestHeightMm => LitHeightMm is { } lit ? Math.Max(lit, StrokeHeightMm) : null;

    /// <summary>
    /// The scale, no less than the one given, at which modules light all these pieces at once: a piece lit at
    /// its own smallest height may need one module fewer, or one more, at the height another piece asks for.
    /// </summary>
    /// <param name="round">Rounds a scale up to one the shop can type in as a height.</param>
    public static double? CommonLitScale(IReadOnlyList<PieceReading> readings, double scale,
        Func<double, double> round)
    {
        for (var attempt = 0; attempt < MostAttempts; attempt++)
        {
            scale = round(scale);
            var dark = readings.AsParallel().AsOrdered()
                .FirstOrDefault(reading => !reading.isLitAt(scale * reading.Group.HeightMm));
            if (dark is null)
                return scale;
            var from = Math.Floor(scale * dark.Group.HeightMm / 10 + 1e-6) * 10 + 10;
            if (dark.litFrom(from) is not { } lit)
                return null;
            scale = lit / dark.Group.HeightMm;
        }
        return null;
    }

    /// <summary>Measures every distinct piece, several at a time.</summary>
    public static PieceReading[] ReadAll(IReadOnlyList<PieceGroup> groups, SignContext context)
    {
        var readings = new PieceReading[groups.Count];
        Parallel.For(0, groups.Count, i => readings[i] = Read(groups[i], context));
        return readings;
    }

    private static PieceReading Read(PieceGroup group, SignContext context)
    {
        var lightsInside = context.Module is not null && !context.Construction.IsPanel;
        var least = context.Construction.MinimumStrokeMm;
        var map = MapAt(1, lightsInside ? context.PitchMm : null);
        var modules = lightsInside ? ModulePlacer.Place(map, context.Fit) : null;
        var narrowest = Math.Min(map.NarrowestStroke, NarrowSpots.FindStroke(group.Shape, least) ?? double.MaxValue);
        var isTooNarrow = narrowest < least - 0.05;
        return new PieceReading(group, map)
        {
            Modules = modules,
            isLitAt = height => modules is null || LitPiece.IsLitAt(height / group.HeightMm, FitAt, MapFor),
            litFrom = height => LitPiece.LitFrom(group.HeightMm, height, FitAt, MapFor),
            NarrowestStrokeMm = narrowest,
            IsTooNarrow = isTooNarrow,
            StrokeHeightMm = HeightForStroke(group.HeightMm, narrowest, least, isTooNarrow),
            LitHeightMm = modules is null
                ? 0
                : LitPiece.SmallestHeight(map, group.HeightMm, modules.DarkPoints.Count == 0, FitAt, MapFor),
        };

        ModuleFit FitAt(double scale) => context.FitAt(group.HeightMm, scale);

        StrokeMap MapFor(double scale) => MapAt(scale, FitAt(scale).Pitch);

        StrokeMap MapAt(double scale, double? pitch)
        {
            var step = pitch is { } apart ? LedPlanner.StepFor(apart) : double.MaxValue;
            return new StrokeMap(scale == 1 ? group.Shape : group.Shape.Scale(scale),
                least > 0 ? Math.Min(step, least / StepsAcrossLeast) : step);
        }
    }

    private static double HeightForStroke(double height, double narrowest, double least, bool isTooNarrow)
    {
        var needed = Math.Ceiling(height * least / Math.Max(narrowest, 0.01) / 10 - 1e-6) * 10;
        return isTooNarrow ? needed : Math.Min(needed, height);
    }
}
