using System.Collections.Concurrent;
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

    // A stroke under the least one allowed by this share of it is called wide enough.
    private const double NarrowerThanFelt = 0.01;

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
        var narrowest = NarrowestAt(1, map);
        var isTooNarrow = IsUnder(narrowest);
        var litHeights = new ConcurrentDictionary<double, bool>();
        return new PieceReading(group, map)
        {
            Modules = modules,
            isLitAt = height => modules is null || IsLitAt(height),
            litFrom = height => LitPiece.LitFrom(group.HeightMm, height, IsLitAt),
            NarrowestStrokeMm = narrowest,
            IsTooNarrow = isTooNarrow,
            StrokeHeightMm = HeightForStroke(),
            LitHeightMm = modules is null
                ? 0
                : LitPiece.SmallestHeight(map, group.HeightMm, modules.DarkPoints.Count == 0, FitAt, IsLitAt),
        };

        ModuleFit FitAt(double scale) => context.FitAt(group.HeightMm, scale);

        StrokeMap MapFor(double scale) => MapAt(scale, FitAt(scale).Pitch);

        // Several notices ask about the same heights, and a large letter takes long to read.
        bool IsLitAt(double height) => litHeights.GetOrAdd(height, tall =>
        {
            var scale = tall / group.HeightMm;
            return ModulePlacer.Place(MapFor(scale), FitAt(scale)).DarkPoints.Count == 0;
        });

        bool IsUnder(double stroke) => stroke < least * (1 - NarrowerThanFelt);

        double NarrowestAt(double scale, StrokeMap drawn) => Math.Min(drawn.NarrowestStroke,
            NarrowSpots.FindStroke(group.ShapeAt(scale), least) ?? double.MaxValue);

        // The shop will do as told and look again, so the height is measured the way it will be then.
        double HeightForStroke()
        {
            var needed = Math.Ceiling(group.HeightMm * least / Math.Max(narrowest, 0.01) / 10 - 1e-6) * 10;
            if (!isTooNarrow)
                return Math.Min(needed, group.HeightMm);
            for (var tries = 0; tries < MostAttempts && IsUnder(NarrowestWhen(needed / group.HeightMm)); tries++)
                needed += 10;
            return needed;
        }

        double NarrowestWhen(double scale) =>
            NarrowestAt(scale, lightsInside ? MapFor(scale) : MapAt(scale, null));

        StrokeMap MapAt(double scale, double? pitch)
        {
            var step = pitch is { } apart ? LedPlanner.StepFor(apart) : double.MaxValue;
            return new StrokeMap(group.ShapeAt(scale),
                least > 0 ? Math.Min(step, least / StepsAcrossLeast) : step);
        }
    }
}
