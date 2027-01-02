using Clipper2Lib;

namespace VietnamNest.Shop.Signs;

/// <summary>One side wall laid flat, cut into lengths that fit the sheet.</summary>
internal sealed record FlatStrip(double LengthMm, IReadOnlyList<StripBend> Bends)
{
    /// <summary>As <see cref="ReturnStrip.JoinMm"/>.</summary>
    public double JoinMm { get; init; }
}

/// <summary>
/// Lays the wall along one boundary flat. The wall stands just inside the letter, so its length is that of
/// its own middle: shorter than the outline where the wall turns inward, longer round a counter.
/// </summary>
internal static class StripUnroller
{
    /// <summary>How much two lengths of one wall, or the two ends of a coil strip, overlap where they join.</summary>
    public const double OverlapMm = 15;

    private const double ClearOfBend = 20;
    private const double LeastBetweenBends = 1;

    // Points this close belong to one rounded corner when they turn enough together.
    private const double CornerLength = 3;
    private const double SmallestBend = 25 * Math.PI / 180;

    // A very sharp corner is flattened by hand, so it takes no more than this many thicknesses.
    private const double SharpestShare = 4;

    /// <param name="longest">
    /// The longest strip a sheet gives; null for thin coil, whose end is glued over its own start.
    /// </param>
    public static IReadOnlyList<FlatStrip> Unroll(PathD boundary, double thickness, double? longest)
    {
        var points = WithoutRepeats(boundary);
        if (points.Count < 3)
            return [];
        var turns = points.Select((_, i) => TurnAt(points, i)).ToArray();
        var corners = FindCorners(points, turns);
        var seam = SeamAt(points, corners);
        var (distances, length) = MeasureMiddle(points, turns, thickness, seam);
        var bends = corners.Where(corner => corner.Index != seam)
            .Select(corner => new StripBend(distances[corner.Index], corner.Turn * 180 / Math.PI))
            .OrderBy(bend => bend.AtMm)
            .ToList();
        bends = JoinClose(bends, Math.Max(LeastBetweenBends, thickness));
        if (longest is not { } most)
        {
            // The end goes on round the corner it meets its start at.
            var atSeam = corners.Where(corner => corner.Index == seam)
                .Select(corner => new StripBend(length, corner.Turn * 180 / Math.PI));
            return [new FlatStrip(length + OverlapMm, [.. bends, .. atSeam]) { JoinMm = OverlapMm }];
        }
        return length > most ? SplitToFit(length, bends, most) : [new FlatStrip(length, bends)];
    }

    /// <summary>Two corners closer than the wall is thick are bent as one.</summary>
    private static List<StripBend> JoinClose(List<StripBend> bends, double least)
    {
        var joined = new List<StripBend>();
        foreach (var bend in bends)
        {
            if (joined.Count > 0 && bend.AtMm - joined[^1].AtMm < least)
                joined[^1] = new StripBend((joined[^1].AtMm + bend.AtMm) / 2, joined[^1].Degrees + bend.Degrees);
            else
                joined.Add(bend);
        }
        return joined;
    }

    private static List<PointD> WithoutRepeats(PathD boundary)
    {
        var points = new List<PointD>();
        for (var i = 0; i < boundary.Count; i++)
        {
            if (Distance(boundary[i], boundary[(i + 1) % boundary.Count]) > 1e-6)
                points.Add(boundary[i]);
        }
        return points;
    }

    // Positive to the left.
    private static double TurnAt(List<PointD> points, int index)
    {
        var (before, at, after) = (Wrapped(points, index - 1), points[index], Wrapped(points, index + 1));
        var (ux, uy, vx, vy) = (at.x - before.x, at.y - before.y, after.x - at.x, after.y - at.y);
        return Math.Atan2(ux * vy - uy * vx, ux * vx + uy * vy);
    }

    private static List<(int Index, double Turn)> FindCorners(List<PointD> points, double[] turns)
    {
        var corners = new List<(int, double)>();
        foreach (var group in GroupClosePoints(points))
        {
            var span = group.Skip(1).Sum(index => Distance(points[index], Wrapped(points, index - 1)));
            var turn = group.Sum(index => turns[index]);
            if (span <= CornerLength && Math.Abs(turn) >= SmallestBend)
                corners.Add((group[group.Count / 2], turn));
            else if (span > CornerLength)
                corners.AddRange(group.Where(i => Math.Abs(turns[i]) >= SmallestBend).Select(i => (i, turns[i])));
        }
        return corners;
    }

    // Runs of points joined by short edges, starting after a long edge.
    private static List<List<int>> GroupClosePoints(List<PointD> points)
    {
        var start = Enumerable.Range(0, points.Count)
            .FirstOrDefault(i => Distance(Wrapped(points, i - 1), points[i]) > CornerLength);
        var groups = new List<List<int>>();
        for (var offset = 0; offset < points.Count; offset++)
        {
            var index = (start + offset) % points.Count;
            if (groups.Count == 0 || Distance(Wrapped(points, index - 1), points[index]) > CornerLength)
                groups.Add([]);
            groups[^1].Add(index);
        }
        return groups;
    }

    // The seam goes at the lowest corner, where it is seen least; without corners, at the lowest point.
    private static int SeamAt(List<PointD> points, List<(int Index, double Turn)> corners)
    {
        var choices = corners.Count > 0 ? corners.Select(corner => corner.Index) : Enumerable.Range(0, points.Count);
        return choices.OrderBy(i => Math.Round(points[i].y, 2)).ThenBy(i => points[i].x).First();
    }

    private static (double[] Distances, double Length) MeasureMiddle(
        List<PointD> points, double[] turns, double thickness, int seam)
    {
        var saved = turns.Select(turn =>
            thickness / 2 * Math.Clamp(Math.Tan(turn / 2), -SharpestShare, SharpestShare)).ToArray();
        var distances = new double[points.Count];
        var length = 0.0;
        for (var offset = 0; offset < points.Count; offset++)
        {
            var (from, to) = ((seam + offset) % points.Count, (seam + offset + 1) % points.Count);
            distances[from] = length;
            length += Math.Max(0, Distance(points[from], points[to]) - saved[from] - saved[to]);
        }
        return (distances, length);
    }

    private static List<FlatStrip> SplitToFit(double length, List<StripBend> bends, double longest)
    {
        var strips = new List<FlatStrip>();
        var start = 0.0;
        while (length - start > longest)
        {
            var end = MoveClearOfBends(start + EvenShare(length - start, longest), bends, start);
            strips.Add(Section(start, end) with { JoinMm = OverlapMm });
            start = end - OverlapMm;
        }
        strips.Add(Section(start, length));
        return strips;

        FlatStrip Section(double from, double to) => new(to - from, bends
            .Where(bend => bend.AtMm > from && bend.AtMm < to)
            .Select(bend => bend with { AtMm = bend.AtMm - from }).ToList());
    }

    // As few lengths as will do, all about as long: a scrap of 30 mm at the end is hard to bend and to glue.
    private static double EvenShare(double rest, double longest)
    {
        var count = Math.Ceiling((rest - OverlapMm) / (longest - OverlapMm) - 1e-9);
        return (rest + (count - 1) * OverlapMm) / count;
    }

    private static double MoveClearOfBends(double end, List<StripBend> bends, double start)
    {
        var clear = end;
        foreach (var bend in Enumerable.Reverse(bends))
        {
            if (Math.Abs(bend.AtMm - clear) < ClearOfBend)
                clear = bend.AtMm - ClearOfBend;
        }
        // Bends too close together everywhere: join on a bend rather than never end.
        return clear - start > 2 * ClearOfBend + OverlapMm ? clear : end;
    }

    private static PointD Wrapped(List<PointD> points, int index) =>
        points[(index % points.Count + points.Count) % points.Count];

    private static double Distance(PointD a, PointD b) =>
        Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y));
}
