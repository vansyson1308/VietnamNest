using Clipper2Lib;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Importing;

/// <summary>One closed outline found in the file.</summary>
internal sealed record Loop(PathD Points, int Group, bool IsCurve)
{
    public RectD Bounds { get; } = Geo.Bounds([Points]);
    public double Length { get; } = Geo.PathLength(Points, true);
    public double Area { get; } = Math.Abs(Clipper.Area(Points));
    public double Width => Bounds.right - Bounds.left;
    public double Height => Bounds.bottom - Bounds.top;
    public PointD Center => new((Bounds.left + Bounds.right) / 2, (Bounds.top + Bounds.bottom) / 2);
}

/// <summary>A straight piece of a line that is not known to be closed.</summary>
/// <param name="Line">Which line of the file it came from.</param>
internal readonly record struct Piece(PointD A, PointD B, int Group, bool IsCurve, int Line = -1);

/// <summary>
/// Takes out what is drawn twice. A closed outline is only ever dropped whole, so a shared edge never
/// opens the shape beside it.
/// </summary>
internal sealed class LineCleaner(ImportSettings settings, List<FileIssue> issues)
{
    /// <summary>Points this close are the same point; far below what any cutter can follow.</summary>
    public const double SamePoint = 0.02;

    /// <summary>Shorter than this is nothing.</summary>
    private const double Nothing = 1e-4;

    private const double StraightMatch = 0.005;
    private const double ShortestOverlap = 0.5;
    private const int DensePoints = 200;

    /// <summary>A stretch of one piece, from and to measured along it, with where the other piece ends.</summary>
    private readonly record struct Span(double From, double To, PointD Start, PointD End);

    private readonly List<double> lineLengths = [];

    public List<Loop> Loops { get; private set; } = [];
    public List<Piece> Pieces { get; private set; } = [];
    public double LengthBefore { get; private set; }
    public double DuplicateLength { get; private set; }

    // Chords of two copies of a curve may start at different points, so they match less closely.
    private double CurveMatch => Math.Max(0.03, 3 * settings.ChordMm);

    public void Run(IReadOnlyList<(DrawnPath Path, int Group)> paths)
    {
        var areas = new List<Loop>();
        var dots = 0;
        foreach (var (path, group) in paths)
        {
            var points = WithoutRepeats(path.Points, path.Closed);
            if (Geo.PathLength(points, path.Closed) < 10 * Nothing)
            {
                dots++;
                continue;
            }
            Sort(path with { Points = Thin(path, points) }, group, areas);
        }

        if (dots > 0)
            issues.Add(new FileIssue(IssueKind.ZeroLength, NoticeLevel.Info, $"Bỏ {dots} nét dài bằng 0.")
            {
                Fixed = true,
            });
        DropRepeatedLoops();
        AddAreas(areas);
        LengthBefore = Loops.Sum(loop => loop.Length) + DuplicateLength + Pieces.Sum(Length);
        DropRepeatedPieces();
    }

    public static double Length(Piece piece) => Geo.Distance(piece.A, piece.B);

    private void Sort(DrawnPath path, int group, List<Loop> areas)
    {
        var points = path.Points;
        var closes = path.Closed || Geo.Distance(points[0], points[^1]) <= SamePoint;
        if (closes && !path.Closed && points.Count > 3)
            points.RemoveAt(points.Count - 1);
        if (closes && points.Count > 2)
        {
            (path.FromFill ? areas : Loops).Add(new Loop(points, group, path.IsCurve));
            return;
        }
        for (var i = 1; i < points.Count; i++)
            Pieces.Add(new Piece(points[i - 1], points[i], group, path.IsCurve, lineLengths.Count));
        lineLengths.Add(Geo.PathLength(points, false));
    }

    private static PathD WithoutRepeats(PathD path, bool closed)
    {
        var points = new PathD(path.Count);
        foreach (var point in path)
        {
            if (points.Count == 0 || Geo.Distance(points[^1], point) > Nothing)
                points.Add(point);
        }
        while (closed && points.Count > 1 && Geo.Distance(points[0], points[^1]) <= Nothing)
            points.RemoveAt(points.Count - 1);
        return points;
    }

    // Curves saved as thousands of tiny steps make the machine stutter.
    private PathD Thin(DrawnPath path, PathD points)
    {
        if (path.IsCurve || points.Count < DensePoints)
            return points;
        var ring = path.Closed ? new PathD(points.Append(points[0])) : points;
        var thin = Clipper.RamerDouglasPeucker(ring, 0.01);
        if (path.Closed && thin.Count > 1)
            thin.RemoveAt(thin.Count - 1);
        if (thin.Count < 3 || thin.Count > points.Count / 2)
            return points;
        issues.Add(new FileIssue(IssueKind.DenseCurve, NoticeLevel.Info,
            $"Đường cong {points.Count} điểm đã rút còn {thin.Count} điểm, lệch không quá 0.01 mm.",
            points[0].x, points[0].y)
        { Fixed = true });
        return thin;
    }

    private void DropRepeatedLoops()
    {
        var kept = new List<Loop>(Loops.Count);
        var bySize = new Dictionary<(long, long), List<Loop>>();
        foreach (var loop in Loops)
        {
            var twin = LikelyTwins(bySize, loop).FirstOrDefault(other => Covers(other, loop));
            if (twin != null)
            {
                issues.Add(Duplicate(loop.Points[0], loop.Length, "hình"));
                DuplicateLength += loop.Length;
                continue;
            }
            kept.Add(loop);
            var key = SizeKey(loop, 0, 0);
            if (!bySize.TryGetValue(key, out var same))
                bySize.Add(key, same = []);
            same.Add(loop);
        }
        Loops = kept;
    }

    private static (long, long) SizeKey(Loop loop, int stepX, int stepY) =>
        ((long)Math.Floor(loop.Center.x) + stepX, (long)Math.Floor(loop.Center.y) + stepY);

    private static IEnumerable<Loop> LikelyTwins(Dictionary<(long, long), List<Loop>> bySize, Loop loop)
    {
        for (var x = -1; x <= 1; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                if (!bySize.TryGetValue(SizeKey(loop, x, y), out var near))
                    continue;
                foreach (var other in near.Where(other => SameBounds(other.Bounds, loop.Bounds)))
                    yield return other;
            }
        }
    }

    private static bool SameBounds(RectD a, RectD b) =>
        Math.Abs(a.left - b.left) < 0.05 && Math.Abs(a.right - b.right) < 0.05
        && Math.Abs(a.top - b.top) < 0.05 && Math.Abs(a.bottom - b.bottom) < 0.05;

    /// <summary>True when every part of one outline runs along the other.</summary>
    private bool Covers(Loop other, Loop loop)
    {
        var match = other.IsCurve || loop.IsCurve ? CurveMatch : StraightMatch;
        if (Math.Abs(other.Length - loop.Length) > 0.005 * loop.Length + match)
            return false;
        var grid = new SegmentGrid(other.Bounds, other.Points.Count);
        for (var i = 0; i < other.Points.Count; i++)
            grid.Add(i, other.Points[i], other.Points[(i + 1) % other.Points.Count]);
        var near = new List<int>();
        return RunsAlong(loop, match, point =>
        {
            grid.Near(point, point, match, near);
            return near.Any(i => Geo.DistanceToSegment(point, other.Points[i],
                other.Points[(i + 1) % other.Points.Count]) <= match);
        });
    }

    // Corners and the middle of each side; a side that leaves and comes back is longer, which the caller checks.
    private static bool RunsAlong(Loop loop, double match, Func<PointD, bool> isNear)
    {
        for (var i = 0; i < loop.Points.Count; i++)
        {
            var (a, b) = (loop.Points[i], loop.Points[(i + 1) % loop.Points.Count]);
            if (!isNear(a) || Geo.Distance(a, b) > match && !isNear(Geo.Middle(a, b)))
                return false;
        }
        return true;
    }

    // The edge of a filled area says nothing new where a line is drawn round it.
    private void AddAreas(List<Loop> areas)
    {
        if (areas.Count == 0)
            return;
        var lines = Loops.SelectMany(Sides).Concat(Pieces).ToList();
        var grid = Grid(lines);
        var near = new List<int>();
        var match = Math.Max(0.05, CurveMatch);
        var lone = areas.Where(area => !RunsAlong(area, match, point =>
        {
            grid.Near(point, point, match, near);
            return near.Any(i => Geo.DistanceToSegment(point, lines[i].A, lines[i].B) <= match);
        })).ToList();
        var drawn = Loops;
        Loops = lone;
        DropRepeatedLoops();
        Loops = [.. drawn, .. Loops];
    }

    internal static IEnumerable<Piece> Sides(Loop loop)
    {
        for (var i = 0; i < loop.Points.Count; i++)
            yield return new Piece(loop.Points[i], loop.Points[(i + 1) % loop.Points.Count], loop.Group, loop.IsCurve);
    }

    internal static SegmentGrid Grid(List<Piece> pieces)
    {
        var grid = new SegmentGrid(Geo.Bounds(pieces.Select(piece => new PathD { piece.A, piece.B })), pieces.Count);
        for (var i = 0; i < pieces.Count; i++)
            grid.Add(i, pieces[i].A, pieces[i].B);
        return grid;
    }

    private void DropRepeatedPieces()
    {
        if (Pieces.Count == 0)
            return;
        var kept = Loops.SelectMany(Sides).ToList();
        var fixedCount = kept.Count;
        var bounds = Geo.Bounds(Loops.Select(loop => loop.Points)
            .Concat(Pieces.Select(piece => new PathD { piece.A, piece.B })));
        var grid = new SegmentGrid(bounds, kept.Count + Pieces.Count);
        for (var i = 0; i < kept.Count; i++)
            grid.Add(i, kept[i].A, kept[i].B);

        // Long lines first, each from end to end, so that a short copy lying on a long line is what goes.
        foreach (var line in Pieces.GroupBy(piece => piece.Line).OrderByDescending(line => lineLengths[line.Key]))
            KeepNew(line, kept, grid);
        Pieces = kept.GetRange(fixedCount, kept.Count - fixedCount);
    }

    private void KeepNew(IEnumerable<Piece> line, List<Piece> kept, SegmentGrid grid)
    {
        var near = new List<int>();
        var doubled = 0.0;
        PointD? at = null;
        foreach (var piece in line)
        {
            grid.Near(piece.A, piece.B, CurveMatch, near);
            var rest = Uncovered(piece, near.Select(i => kept[i]));
            var covered = Length(piece) - rest.Sum(Length);
            if (covered > SamePoint)
            {
                doubled += covered;
                at ??= piece.A;
            }
            foreach (var left in rest)
            {
                grid.Add(kept.Count, left.A, left.B);
                kept.Add(left);
            }
        }

        DuplicateLength += doubled;
        if (at is { } place)
            issues.Add(Duplicate(place, doubled, "nét"));
    }

    /// <summary>What is left of a piece after taking out the stretches where others run.</summary>
    private List<Piece> Uncovered(Piece piece, IEnumerable<Piece> others)
    {
        var length = Length(piece);
        var spans = others.Select(other => Overlap(piece, length, other)).OfType<Span>().OrderBy(span => span.From)
            .ToList();
        if (spans.Count == 0)
            return [piece];

        var left = Gaps(piece, spans, length, piece.IsCurve ? CurveMatch : 2 * StraightMatch);
        return !piece.IsCurve && left.Count > 0 && length - left.Sum(Length) < ShortestOverlap ? [piece] : left;
    }

    // A remainder starts where the other line ends, not beside it, so the two still meet.
    private static List<Piece> Gaps(Piece piece, List<Span> spans, double length, double slack)
    {
        var gaps = new List<Piece>();
        var (reached, place) = (0.0, piece.A);
        foreach (var span in spans)
        {
            if (span.From > reached + slack)
                gaps.Add(piece with { A = place, B = span.Start });
            if (span.To > reached)
                (reached, place) = (span.To, span.End);
        }
        if (length > reached + slack)
            gaps.Add(piece with { A = place });
        return gaps;
    }

    /// <summary>The stretch of a piece that runs along another.</summary>
    private Span? Overlap(Piece piece, double length, Piece other)
    {
        var bothStraight = !piece.IsCurve && !other.IsCurve;
        var match = bothStraight ? StraightMatch : CurveMatch;
        var along = piece.B.Minus(piece.A).Times(1 / length);
        var side = other.B.Minus(other.A);
        if (Math.Abs(Geo.Cross(along, side)) / side.Length() > (bothStraight ? 0.01 : 0.15))
            return null;

        var (near, far) = Geo.Dot(along, side) >= 0 ? (other.A, other.B) : (other.B, other.A);
        var (start, end) = (Geo.Dot(near.Minus(piece.A), along), Geo.Dot(far.Minus(piece.A), along));
        var (from, to) = (Math.Max(0, start), Math.Min(length, end));
        if (to - from < 1e-6)
            return null;

        // A straight line beside a curve only touches it: that is no copy unless it lies there whole.
        if (piece.IsCurve != other.IsCurve && (from > match || to < length - match))
            return null;
        var (first, last) = (piece.A.Plus(along.Times(from)), piece.A.Plus(along.Times(to)));
        return Geo.DistanceToSegment(first, other.A, other.B) <= match
            && Geo.DistanceToSegment(last, other.A, other.B) <= match
            ? new Span(from, to, start >= 0 ? near : piece.A, end <= length ? far : piece.B)
            : null;
    }

    private static FileIssue Duplicate(PointD at, double length, string what) =>
        new(IssueKind.Duplicate, NoticeLevel.Warning,
            what == "hình"
                ? $"Hình vẽ hai lần chồng lên nhau, dài {length:0.0} mm. Đã bỏ một bản."
                : $"Nét vẽ trùng dài {length:0.0} mm. Đã bỏ phần trùng.",
            at.x, at.y)
        {
            Fixed = true,
            SizeMm = length,
        };
}
