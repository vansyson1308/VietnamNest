using Clipper2Lib;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Importing;

/// <summary>
/// Finds cuts that cross, that run on top of each other, or that leave less between them than burns away.
/// </summary>
internal sealed class CloseLines(ImportSettings settings, List<FileIssue> issues, CancellationToken cancel)
{
    private const double SamePoint = LineCleaner.SamePoint;
    private const double SameEdge = 0.005;

    /// <summary>One side of an outline, or of an open line, with how far along it starts.</summary>
    private readonly record struct Side(PointD A, PointD B, int Line, double At);

    private readonly List<Side> sides = [];
    private readonly List<double> lengths = [];
    private readonly Dictionary<(int, int), (PointD At, int Count)> crossings = [];
    private readonly Dictionary<(int, int), (PointD At, double Length)> shared = [];
    private readonly Dictionary<(long, long), (PointD At, double Gap)> narrow = [];

    public void Check(IReadOnlyList<Loop> loops, IReadOnlyList<(PathD Points, int Group)> open)
    {
        foreach (var loop in loops)
            AddLine(loop.Points, true);
        foreach (var (points, _) in open)
            AddLine(points, false);
        if (sides.Count == 0)
            return;

        var bounds = Geo.Bounds(loops.Select(loop => loop.Points).Concat(open.Select(line => line.Points)));
        var grid = new SegmentGrid(bounds, sides.Count);
        for (var i = 0; i < sides.Count; i++)
            grid.Add(i, sides[i].A, sides[i].B);

        var near = new List<int>();
        for (var i = 0; i < sides.Count; i++)
        {
            if (i % 1000 == 0)
                cancel.ThrowIfCancellationRequested();
            grid.Near(sides[i].A, sides[i].B, settings.KerfMm, near);
            foreach (var j in near)
            {
                if (j > i)
                    Compare(sides[i], sides[j], loops.Count);
            }
        }
        Report(loops.Count);
    }

    private void AddLine(PathD points, bool closed)
    {
        var at = 0.0;
        for (var i = 0; i < (closed ? points.Count : points.Count - 1); i++)
        {
            var side = new Side(points[i], points[(i + 1) % points.Count], lengths.Count, at);
            sides.Add(side);
            at += Geo.Distance(side.A, side.B);
        }
        lengths.Add(at);
    }

    private void Compare(Side a, Side b, int loopCount)
    {
        var lines = (a.Line, b.Line);
        if (Geo.Crossing(a.A, a.B, b.A, b.B) is { } crossing && IsAwayFromEnds(crossing, a)
            && IsAwayFromEnds(crossing, b))
        {
            var before = crossings.GetValueOrDefault(lines);
            crossings[lines] = (before.Count == 0 ? crossing : before.At, before.Count + 1);
            return;
        }
        if (a.Line >= loopCount || b.Line >= loopCount)
            return;
        if (a.Line != b.Line && SharedLength(a, b) is > 0 and var length)
        {
            var before = shared.GetValueOrDefault(lines);
            shared[lines] = (before.Length == 0 ? a.A : before.At, before.Length + length);
            return;
        }
        if (settings.KerfMm > 0)
            CompareGap(a, b);
    }

    private static bool IsAwayFromEnds(PointD point, Side side) =>
        Geo.Distance(point, side.A) > SamePoint && Geo.Distance(point, side.B) > SamePoint;

    private static double SharedLength(Side a, Side b)
    {
        var length = Geo.Distance(a.A, a.B);
        var along = a.B.Minus(a.A).Times(1 / length);
        var (start, end) = (Geo.Dot(b.A.Minus(a.A), along), Geo.Dot(b.B.Minus(a.A), along));
        var (from, to) = (Math.Max(0, Math.Min(start, end)), Math.Min(length, Math.Max(start, end)));
        if (to - from <= SamePoint)
            return 0;
        var (first, last) = (a.A.Plus(along.Times(from)), a.A.Plus(along.Times(to)));
        return Geo.DistanceToSegment(first, b.A, b.B) <= SameEdge && Geo.DistanceToSegment(last, b.A, b.B) <= SameEdge
            ? to - from
            : 0;
    }

    private void CompareGap(Side a, Side b)
    {
        // Near a corner two sides are always close; only count places far apart along the outline.
        if (a.Line == b.Line && AlongOutline(a, b) < 10 * settings.KerfMm)
            return;
        var gap = Geo.SegmentDistance(a.A, a.B, b.A, b.B);
        if (gap >= settings.KerfMm || gap <= SamePoint)
            return;
        var at = NearestPlace(a, b);
        var cell = ((long)Math.Floor(at.x / 10), (long)Math.Floor(at.y / 10));
        if (!narrow.TryGetValue(cell, out var known) || gap < known.Gap)
            narrow[cell] = (at, gap);
    }

    private double AlongOutline(Side a, Side b)
    {
        var (aEnd, bEnd) = (a.At + Geo.Distance(a.A, a.B), b.At + Geo.Distance(b.A, b.B));
        var forward = Math.Max(0, b.At - aEnd);
        var backward = Math.Max(0, lengths[a.Line] - bEnd + a.At);
        return Math.Min(forward, backward);
    }

    private static PointD NearestPlace(Side a, Side b) => new (PointD From, PointD To)[]
    {
        (a.A, Geo.Nearest(a.A, b.A, b.B)), (a.B, Geo.Nearest(a.B, b.A, b.B)),
        (b.A, Geo.Nearest(b.A, a.A, a.B)), (b.B, Geo.Nearest(b.B, a.A, a.B)),
    }.MinBy(pair => Geo.Distance(pair.From, pair.To)).From;

    private void Report(int loopCount)
    {
        foreach (var ((first, second), (at, count)) in crossings)
        {
            if (first == second)
                issues.Add(new FileIssue(IssueKind.SelfCrossing, NoticeLevel.Problem,
                    $"Hình tự cắt chính nó ở {count} chỗ. Sửa lại nét trong file vẽ.", at.x, at.y));
            else
                issues.Add(new FileIssue(IssueKind.ShapesCross, NoticeLevel.Problem,
                    first < loopCount && second < loopCount
                        ? "Hai hình chồng lên nhau, nét cắt đi qua nhau. Tách ra hoặc gộp thành một hình."
                        : "Có nét cắt ngang qua hình. Xóa nét thừa, hoặc để ở lớp khắc nếu là nét khắc.", at.x, at.y));
        }
        foreach (var (at, length) in shared.Values.Where(edge => edge.Length > 1))
        {
            issues.Add(new FileIssue(IssueKind.SharedEdge, NoticeLevel.Info,
                $"Hai hình dùng chung cạnh dài {length:0.0} mm, máy sẽ cắt cạnh này hai lần.", at.x, at.y)
            {
                SizeMm = length,
            });
        }
        foreach (var (at, gap) in narrow.Values)
        {
            issues.Add(new FileIssue(IssueKind.NarrowerThanKerf, NoticeLevel.Warning,
                $"Hai nét cắt chỉ cách nhau {gap:0.00} mm, hẹp hơn mạch cắt {settings.KerfMm:0.##} mm. "
                + "Chỗ này sẽ cháy mất.", at.x, at.y)
            {
                SizeMm = gap,
            });
        }
    }
}
