namespace VietnamNest.Shop.Signs.Strokes;

/// <summary>A line that can be read at any distance along it. Open lines go on straight past their ends.</summary>
internal sealed class StrokeTrack
{
    // The last points of a center line can lean toward a corner of the stroke's end.
    private const int HookedPoints = 2;

    private readonly List<StrokePoint> points;
    private readonly double[] distances;

    public StrokeTrack(List<StrokePoint> line, bool closed)
    {
        IsClosed = closed;
        points = closed ? [.. line, line[0]] : line;
        distances = new double[points.Count];
        for (var i = 1; i < points.Count; i++)
            distances[i] = distances[i - 1] + points[i].DistanceTo(points[i - 1]);
    }

    public bool IsClosed { get; }
    public double Length => distances[^1];

    public StrokePoint At(double distance)
    {
        if (points.Count == 1)
            return points[0];
        if (IsClosed)
            distance = (distance % Length + Length) % Length;
        var found = Array.BinarySearch(distances, distance);
        var index = Math.Clamp(found >= 0 ? found : ~found - 1, 0, points.Count - 2);
        var span = distances[index + 1] - distances[index];
        var share = span > 0 ? (distance - distances[index]) / span : 0;
        var (from, to) = (points[index], points[index + 1]);
        var half = from.HalfWidth + (to.HalfWidth - from.HalfWidth) * Math.Clamp(share, 0, 1);
        return StrokePoint.Between(from, to, share) with { HalfWidth = half };
    }

    /// <summary>Rows of modules side by side along one stroke, spread evenly over its width.</summary>
    public static IEnumerable<StrokeTrack> Rows(StrokeLine line, int count, double step)
    {
        var center = StrokeLine.Smooth(line.Points, line.IsClosed, 3);
        if (!line.IsClosed)
            center = ReachEnds(center, line.StartsFree, line.EndsFree, step);
        var track = new StrokeTrack(center, line.IsClosed);
        if (count == 1)
            return [track];
        return Enumerable.Range(0, count)
            .Select(row => new StrokeTrack(track.Beside(2 * (row + 0.5) / count - 1, step), line.IsClosed));
    }

    // The center line of a blunt stroke stops half a width before its end; a row goes on to the end.
    private static List<StrokePoint> ReachEnds(List<StrokePoint> center, bool start, bool end, double step)
    {
        var reached = new List<StrokePoint>(center);
        if (reached.Count > 6 * HookedPoints)
        {
            reached = reached.GetRange(start ? HookedPoints : 0, reached.Count
                - (start ? HookedPoints : 0) - (end ? HookedPoints : 0));
        }
        var track = new StrokeTrack([.. reached], false);
        if (end)
            reached.AddRange(Beyond(track, track.Length, -1, step));
        if (start)
            reached.InsertRange(0, Beyond(track, 0, 1, step).Reverse());
        return reached;
    }

    // Points past one end, going on in the direction the line has over its last half width.
    private static IEnumerable<StrokePoint> Beyond(StrokeTrack track, double end, int inward, double step)
    {
        var tip = track.At(end);
        var span = Math.Min(track.Length, Math.Max(6 * step, tip.HalfWidth));
        var back = track.At(end + inward * span);
        var length = Math.Max(tip.DistanceTo(back), 1e-9);
        var reach = 1.2 * tip.HalfWidth + HookedPoints * step;
        var far = new StrokePoint(tip.X + (tip.X - back.X) / length * reach,
            tip.Y + (tip.Y - back.Y) / length * reach, tip.HalfWidth);
        var count = (int)Math.Ceiling(reach / step);
        return Enumerable.Range(1, count).Select(i => StrokePoint.Between(tip, far, (double)i / count));
    }

    private List<StrokePoint> Beside(double shareOfHalfWidth, double step)
    {
        var count = IsClosed ? points.Count - 1 : points.Count;
        var beside = new List<StrokePoint>(count);
        for (var i = 0; i < count; i++)
        {
            var point = points[i];
            var span = Math.Max(0.5 * point.HalfWidth, 2 * step);
            var (from, to) = (distances[i] - span, distances[i] + span);
            var before = At(IsClosed ? from : Math.Max(0, from));
            var after = At(IsClosed ? to : Math.Min(Length, to));
            var length = Math.Max(before.DistanceTo(after), 1e-9);
            var offset = point.HalfWidth * shareOfHalfWidth / length;
            beside.Add(new StrokePoint(point.X - (after.Y - before.Y) * offset,
                point.Y + (after.X - before.X) * offset, point.HalfWidth));
        }
        return beside;
    }
}
