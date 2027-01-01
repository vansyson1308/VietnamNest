namespace VietnamNest.Shop.Signs.Strokes;

/// <summary>
/// A center line bends near corners and crossings because the stroke is wider there. These steps take
/// that bend out, so a row of modules runs straight to the end of its stroke.
/// </summary>
internal static class StrokeCorners
{
    // A center line that turns this much within half a stroke width is a corner, not a tight curve.
    private const double CornerTurn = 0.95;

    public static IEnumerable<StrokeLine> Split(List<StrokePoint> points, bool closed, bool startsFree,
        bool endsFree, double step)
    {
        var corners = FindCorners(points, closed, step);
        if (closed && corners.Count == 0)
        {
            yield return new StrokeLine(points) { IsClosed = true };
            yield break;
        }
        foreach (var (run, atStart, atEnd) in RunsBetween(points, closed, corners))
        {
            if (run.Count < 3 && points.Count >= 3)
                continue;
            var (startIsFree, endIsFree) = (atStart && startsFree, atEnd && endsFree);
            yield return new StrokeLine(StraightenEnds(run, !startIsFree, !endIsFree, step))
            {
                StartsFree = startIsFree,
                EndsFree = endIsFree,
            };
        }
    }

    /// <summary>Joins two lines that meet in a crossing by a straight run across it.</summary>
    public static List<StrokePoint> Bridge(List<StrokePoint> before, List<StrokePoint> after, double step)
    {
        var reach = before[^1].HalfWidth;
        var first = CutEnd(before, Math.Min(reach, 0.4 * StrokeLine.LengthOf(before)));
        var last = CutStart(after, Math.Min(reach, 0.4 * StrokeLine.LengthOf(after)));
        return [.. first, .. Straight(first[^1], last[0], step), .. last];
    }

    public static List<StrokePoint> CloseRing(List<StrokePoint> points, double step)
    {
        var reach = Math.Min(points[0].HalfWidth, 0.2 * StrokeLine.LengthOf(points));
        var open = CutStart(CutEnd(points, reach), reach);
        return [.. open, .. Straight(open[^1], open[0], step)];
    }

    private static IEnumerable<(List<StrokePoint> Run, bool AtStart, bool AtEnd)> RunsBetween(
        List<StrokePoint> points, bool closed, List<int> corners)
    {
        if (closed)
        {
            for (var i = 0; i < corners.Count; i++)
            {
                var end = i + 1 < corners.Count ? corners[i + 1] : corners[0] + points.Count;
                var run = new List<StrokePoint>();
                for (var j = corners[i]; j <= end; j++)
                    run.Add(points[j % points.Count]);
                yield return (run, false, false);
            }
            yield break;
        }
        var start = 0;
        foreach (var corner in corners)
        {
            yield return (points.GetRange(start, corner - start + 1), start == 0, false);
            start = corner;
        }
        yield return (points.GetRange(start, points.Count - start), start == 0, true);
    }

    private static List<int> FindCorners(List<StrokePoint> points, bool closed, double step)
    {
        if (points.Count < 8)
            return [];
        var smooth = StrokeLine.Smooth(points, closed, 2);
        var turns = Enumerable.Range(0, points.Count).Select(i => TurnAt(smooth, closed, i, step)).ToList();
        return Enumerable.Range(0, points.Count)
            .Where(i => turns[i] >= CornerTurn && IsSharpestNearby(points, turns, closed, i, step))
            .ToList();
    }

    private static double TurnAt(List<StrokePoint> points, bool closed, int index, double step)
    {
        var half = points[index].HalfWidth / step;
        var near = Math.Max(1, (int)Math.Round(0.3 * half));
        var far = near + Math.Max(2, (int)Math.Round(0.4 * half));
        if (!closed && (index < far || index + far >= points.Count))
            return 0;
        var into = Heading(At(points, index - far), At(points, index - near));
        var outOf = Heading(At(points, index + near), At(points, index + far));
        return AngleBetween(into, outOf);
    }

    private static bool IsSharpestNearby(List<StrokePoint> points, List<double> turns, bool closed, int index,
        double step)
    {
        var reach = (int)Math.Round(1.3 * points[index].HalfWidth / step);
        for (var offset = -reach; offset <= reach; offset++)
        {
            var other = index + offset;
            if (!closed && (other < 0 || other >= points.Count))
                continue;
            var turn = turns[(other % points.Count + points.Count) % points.Count];
            if (turn > turns[index] || (turn == turns[index] && offset < 0))
                return false;
        }
        return true;
    }

    private static List<StrokePoint> StraightenEnds(List<StrokePoint> points, bool start, bool end, double step)
    {
        if (end)
            points = StraightenEnd(points, step);
        if (!start)
            return points;
        points = [.. Enumerable.Reverse(points)];
        points = StraightenEnd(points, step);
        points.Reverse();
        return points;
    }

    // Puts a straight run, in the direction the line had before, in place of its bent end.
    private static List<StrokePoint> StraightenEnd(List<StrokePoint> points, double step)
    {
        if (points.Count < 4)
            return points;
        var half = points[^1].HalfWidth;
        var reach = Math.Min(1.1 * half, 0.4 * StrokeLine.LengthOf(points));
        var kept = CutEnd(points, reach);
        var last = kept[^1];
        var earlier = CutEnd(kept, Math.Min(half, 0.6 * StrokeLine.LengthOf(kept)))[^1];
        var length = Math.Max(last.DistanceTo(earlier), 1e-9);
        var tip = new StrokePoint(last.X + (last.X - earlier.X) / length * reach,
            last.Y + (last.Y - earlier.Y) / length * reach, last.HalfWidth);
        return [.. kept, .. Straight(last, tip, step), tip];
    }

    private static List<StrokePoint> CutEnd(List<StrokePoint> points, double length)
    {
        var (index, gone) = (points.Count - 1, 0.0);
        while (index > 1)
        {
            gone += points[index].DistanceTo(points[index - 1]);
            if (gone > length)
                break;
            index--;
        }
        return points.GetRange(0, index + 1);
    }

    private static List<StrokePoint> CutStart(List<StrokePoint> points, double length)
    {
        var (index, gone) = (0, 0.0);
        while (index < points.Count - 2)
        {
            gone += points[index].DistanceTo(points[index + 1]);
            if (gone > length)
                break;
            index++;
        }
        return points.GetRange(index, points.Count - index);
    }

    private static IEnumerable<StrokePoint> Straight(StrokePoint from, StrokePoint to, double step)
    {
        var count = Math.Max(1, (int)Math.Round(from.DistanceTo(to) / step));
        for (var i = 1; i < count; i++)
            yield return StrokePoint.Between(from, to, (double)i / count);
    }

    private static StrokePoint At(List<StrokePoint> points, int index) =>
        points[(index % points.Count + points.Count) % points.Count];

    private static double Heading(StrokePoint from, StrokePoint to) => Math.Atan2(to.Y - from.Y, to.X - from.X);

    private static double AngleBetween(double a, double b)
    {
        var angle = Math.Abs(a - b) % (2 * Math.PI);
        return Math.Min(angle, 2 * Math.PI - angle);
    }
}
