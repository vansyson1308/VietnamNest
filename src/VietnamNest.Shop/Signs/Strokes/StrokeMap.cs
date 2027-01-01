using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs.Strokes;

/// <summary>One connected piece of a letter, read as strokes.</summary>
internal sealed class StrokeMap
{
    // Share of the strokes that may be narrower than the one reported as the narrowest.
    private const double Overlooked = 0.05;

    // A stroke that widens faster than this along its length is a pointed end, not a narrow stroke.
    private const double PointedSlope = 0.15;
    private const int SlopeReach = 3;

    public StrokeMap(Region piece, double largestStep = double.MaxValue)
    {
        Field = new DistanceField(piece, largestStep);
        Skeleton = new StrokeSkeleton(Field);
        Lines = StrokeTracer.Trace(Field, Skeleton);
    }

    public DistanceField Field { get; }
    public StrokeSkeleton Skeleton { get; }
    public IReadOnlyList<StrokeLine> Lines { get; }

    /// <summary>The narrowest stroke, pointed ends left out.</summary>
    public double NarrowestStroke => WidthAtRank(Lines.SelectMany(SteadyPoints), Overlooked) ?? TypicalStroke;

    public double TypicalStroke => WidthAtRank(Lines.SelectMany(line => line.Points), 0.5) ?? 2 * Field.Deepest;

    private static IEnumerable<StrokePoint> SteadyPoints(StrokeLine line) => line.Points.Where((_, i) =>
    {
        var before = line.Points[Math.Max(0, i - SlopeReach)];
        var after = line.Points[Math.Min(line.Points.Count - 1, i + SlopeReach)];
        return Math.Abs(after.HalfWidth - before.HalfWidth) <= PointedSlope * before.DistanceTo(after);
    });

    private static double? WidthAtRank(IEnumerable<StrokePoint> points, double rank)
    {
        var widths = points.Select(point => 2 * point.HalfWidth).Order().ToList();
        return widths.Count == 0 ? null : widths[(int)(rank * (widths.Count - 1))];
    }
}
