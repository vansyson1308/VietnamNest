using Clipper2Lib;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Fonts;

/// <summary>A straight line or a cubic curve. A line's controls sit on its ends.</summary>
public readonly record struct OutlineSegment(
    PointD Start, PointD Control1, PointD Control2, PointD End, bool IsCurve);

/// <summary>
/// The closed curves that draw a letter, Y up, as the font has them: overlapping strokes are still apart.
/// <see cref="ToRegion"/> merges them.
/// </summary>
public sealed class GlyphOutline
{
    /// <summary>Largest distance between a chord and the curve it stands for, in millimeters.</summary>
    public const double ChordTolerance = 0.02;

    private const int MostSteps = 2000;

    public static GlyphOutline Empty { get; } = new([]);

    internal GlyphOutline(IReadOnlyList<IReadOnlyList<OutlineSegment>> contours) => Contours = contours;

    public IReadOnlyList<IReadOnlyList<OutlineSegment>> Contours { get; }

    public bool IsEmpty => Contours.Count == 0;

    public GlyphOutline Place(double scale, double dx, double dy) => Transform(scale, 0, 0, scale, dx, dy);

    /// <summary>Maps x to a·x + c·y + dx and y to b·x + d·y + dy.</summary>
    public GlyphOutline Transform(double a, double b, double c, double d, double dx, double dy)
    {
        return new GlyphOutline(Contours.Select(MapContour).ToList());

        IReadOnlyList<OutlineSegment> MapContour(IReadOnlyList<OutlineSegment> contour) =>
            contour.Select(s => new OutlineSegment(
                Map(s.Start), Map(s.Control1), Map(s.Control2), Map(s.End), s.IsCurve)).ToList();

        PointD Map(PointD p) => new(a * p.x + c * p.y + dx, b * p.x + d * p.y + dy);
    }

    public GlyphOutline Add(GlyphOutline other) =>
        IsEmpty ? other : other.IsEmpty ? this : new GlyphOutline([.. Contours, .. other.Contours]);

    /// <summary>The filled area, strokes merged. Scale to millimeters first, or the tolerance means nothing.</summary>
    public Region ToRegion(double tolerance = ChordTolerance) =>
        IsEmpty ? Region.Empty : Region.From(Flatten(tolerance));

    /// <summary>The curves as polygons. Every corner and curve end stays a vertex.</summary>
    public PathsD Flatten(double tolerance = ChordTolerance)
    {
        var paths = new PathsD(Contours.Count);
        foreach (var contour in Contours)
        {
            var path = new PathD();
            foreach (var segment in contour)
                AddChords(path, segment, tolerance);
            paths.Add(path);
        }
        return paths;
    }

    private static void AddChords(PathD path, OutlineSegment segment, double tolerance)
    {
        path.Add(segment.Start);
        var steps = segment.IsCurve ? StepsFor(segment, tolerance) : 1;
        for (var i = 1; i < steps; i++)
            path.Add(At(segment, (double)i / steps));
    }

    // A chord over a parameter step h strays at most h²/8 times the second derivative, which for a
    // cubic is largest at an end.
    private static int StepsFor(OutlineSegment s, double tolerance)
    {
        var bend = Math.Max(SecondDifference(s.Start, s.Control1, s.Control2),
            SecondDifference(s.Control1, s.Control2, s.End));
        var steps = Math.Ceiling(Math.Sqrt(0.75 * bend / tolerance));
        return steps < MostSteps ? Math.Max(1, (int)steps) : MostSteps;
    }

    private static double SecondDifference(PointD a, PointD b, PointD c)
    {
        var x = a.x - 2 * b.x + c.x;
        var y = a.y - 2 * b.y + c.y;
        return Math.Sqrt(x * x + y * y);
    }

    private static PointD At(OutlineSegment s, double t)
    {
        var u = 1 - t;
        var (w0, w1, w2, w3) = (u * u * u, 3 * u * u * t, 3 * u * t * t, t * t * t);
        return new PointD(
            w0 * s.Start.x + w1 * s.Control1.x + w2 * s.Control2.x + w3 * s.End.x,
            w0 * s.Start.y + w1 * s.Control1.y + w2 * s.Control2.y + w3 * s.End.y);
    }
}

/// <summary>Collects a pen's moves into closed contours.</summary>
internal sealed class OutlineBuilder
{
    private readonly List<IReadOnlyList<OutlineSegment>> contours = [];
    private List<OutlineSegment> current = [];
    private PointD start;

    public PointD At { get; private set; }

    public void MoveTo(PointD point)
    {
        Close();
        (start, At) = (point, point);
    }

    public void LineTo(PointD point)
    {
        if (point.x != At.x || point.y != At.y)
            current.Add(new OutlineSegment(At, At, point, point, false));
        At = point;
    }

    public void CurveTo(PointD control1, PointD control2, PointD point)
    {
        current.Add(new OutlineSegment(At, control1, control2, point, true));
        At = point;
    }

    /// <summary>A TrueType curve, raised to the cubic that is exactly the same.</summary>
    public void QuadraticTo(PointD control, PointD point) =>
        CurveTo(Toward(At, control), Toward(point, control), point);

    public GlyphOutline Build()
    {
        Close();
        return contours.Count == 0 ? GlyphOutline.Empty : new GlyphOutline(contours);
    }

    private void Close()
    {
        LineTo(start);
        if (current.Count > 1)
            contours.Add(current);
        current = [];
    }

    private static PointD Toward(PointD from, PointD control) =>
        new(from.x + (control.x - from.x) * 2 / 3, from.y + (control.y - from.y) * 2 / 3);
}
