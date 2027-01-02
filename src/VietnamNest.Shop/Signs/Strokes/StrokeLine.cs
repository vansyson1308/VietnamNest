namespace VietnamNest.Shop.Signs.Strokes;

/// <summary>A point in the middle of a stroke and how far the edge is from there.</summary>
internal readonly record struct StrokePoint(double X, double Y, double HalfWidth)
{
    public double DistanceTo(in StrokePoint other) =>
        Math.Sqrt((other.X - X) * (other.X - X) + (other.Y - Y) * (other.Y - Y));

    public static StrokePoint Between(in StrokePoint a, in StrokePoint b, double share) =>
        new(a.X + (b.X - a.X) * share, a.Y + (b.Y - a.Y) * share, a.HalfWidth + (b.HalfWidth - a.HalfWidth) * share);
}

/// <summary>The center line of one stroke, evenly spaced points from end to end.</summary>
internal sealed class StrokeLine(List<StrokePoint> points)
{
    public List<StrokePoint> Points { get; } = points;

    /// <summary>True for a ring such as the letter O.</summary>
    public bool IsClosed { get; init; }

    /// <summary>True when the stroke ends there, not in another stroke or a corner.</summary>
    public bool StartsFree { get; init; }

    public bool EndsFree { get; init; }

    public double Length => LengthOf(Points);

    /// <summary>The stroke's full width at a rank: 0 the narrowest point, 0.5 the middle one.</summary>
    public double WidthAtRank(double rank)
    {
        var widths = Points.Select(point => 2 * point.HalfWidth).Order().ToList();
        return widths[Math.Min((int)(widths.Count * rank), widths.Count - 1)];
    }

    public static double LengthOf(IReadOnlyList<StrokePoint> points)
    {
        var length = 0.0;
        for (var i = 1; i < points.Count; i++)
            length += points[i].DistanceTo(points[i - 1]);
        return length;
    }

    /// <summary>Averages each point with its neighbors; open ends stay where they are.</summary>
    public static List<StrokePoint> Smooth(IReadOnlyList<StrokePoint> points, bool closed, int reach)
    {
        var count = points.Count;
        var smooth = new List<StrokePoint>(count);
        for (var i = 0; i < count; i++)
        {
            var span = closed ? reach : Math.Min(reach, Math.Min(i, count - 1 - i));
            var (x, y, half) = (0.0, 0.0, 0.0);
            for (var j = -span; j <= span; j++)
            {
                var point = points[((i + j) % count + count) % count];
                (x, y, half) = (x + point.X, y + point.Y, half + point.HalfWidth);
            }
            var total = 2 * span + 1;
            smooth.Add(new StrokePoint(x / total, y / total, half / total));
        }
        return smooth;
    }
}
