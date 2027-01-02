using VietnamNest.Shop.Signs.Strokes;

namespace VietnamNest.Shop.Leds;

/// <summary>
/// The points of a piece that must lie near a module: the middle of every stroke, and everything at least
/// half a pitch from the edge. Points closer to the edge, as in the tips of a star, may lie a little further.
/// </summary>
internal sealed class LightTargets
{
    private readonly List<(double X, double Y)> points = [];
    private readonly int[] modulesNear;
    private readonly int middleCount;
    private readonly double edgeReach;
    private readonly NearbyGrid grid;

    public LightTargets(StrokeMap map, double pitch)
    {
        var field = map.Field;
        var stride = Math.Max(1, (int)(pitch / 14 / field.Step));
        foreach (var node in map.Skeleton.Nodes.Union(NodesBetween(field, pitch / 2, double.MaxValue, stride)))
            AddPoint(field, node);
        middleCount = points.Count;
        foreach (var node in NodesBetween(field, pitch / 4, pitch / 2, 2 * stride))
            AddPoint(field, node);
        modulesNear = new int[points.Count];
        DarkCount = points.Count;
        // A point between two targets is at most this much further away than the nearer one.
        var between = Math.Min(0.71 * stride * field.Step, 0.1 * pitch);
        Reach = (ModuleFit.FurthestShare - 0.01) * pitch - between;
        edgeReach = pitch - 2 * between;
        grid = new NearbyGrid(pitch);
        for (var i = 0; i < points.Count; i++)
            grid.Add(i, points[i].X, points[i].Y);
    }

    /// <summary>How far one module lights a target in the middle of a stroke.</summary>
    public double Reach { get; }

    /// <summary>The same for the target furthest from a module.</summary>
    public double LongestReach => Math.Max(Reach, edgeReach);

    public int Count => points.Count;

    public int DarkCount { get; private set; }

    public (double X, double Y) this[int target] => points[target];

    public double ReachOf(int target) => target < middleCount ? Reach : edgeReach;

    public void Light(double x, double y)
    {
        foreach (var i in grid.Around(x, y, LongestReach))
        {
            if (IsWithin(points[i], x, y, ReachOf(i)) && modulesNear[i]++ == 0)
                DarkCount--;
        }
    }

    public void Reset()
    {
        Array.Clear(modulesNear);
        DarkCount = points.Count;
    }

    public bool HasDarkNear(double x, double y) => grid.Around(x, y, LongestReach)
        .Any(i => modulesNear[i] == 0 && IsWithin(points[i], x, y, ReachOf(i)));

    public bool IsDark(int target) => modulesNear[target] == 0;

    /// <summary>The first dark target from a number on.</summary>
    public int? NextDark(int from)
    {
        for (var i = from; i < points.Count; i++)
        {
            if (modulesNear[i] == 0)
                return i;
        }
        return null;
    }

    /// <summary>The dark target at a share of the way through the list, 0 to 1.</summary>
    public int DarkPointAt(double share)
    {
        var skip = (int)(DarkCount * share);
        for (var i = 0; i < points.Count; i++)
        {
            if (modulesNear[i] == 0 && skip-- == 0)
                return i;
        }
        throw new InvalidOperationException("Every target is lit.");
    }

    /// <summary>The dark targets within a distance, each with how far a module lights it.</summary>
    public List<(double X, double Y, double Reach)> DarkWithin(double x, double y, double distance) =>
        grid.Around(x, y, distance).Where(i => modulesNear[i] == 0 && IsWithin(points[i], x, y, distance))
            .Select(i => (points[i].X, points[i].Y, ReachOf(i))).ToList();

    public IEnumerable<(double X, double Y, double Reach)> DarkOnes()
    {
        for (var i = 0; i < points.Count; i++)
        {
            if (modulesNear[i] == 0)
                yield return (points[i].X, points[i].Y, ReachOf(i));
        }
    }

    private static IEnumerable<int> NodesBetween(DistanceField field, double least, double most, int stride) =>
        Enumerable.Range(0, field.Count).Where(node => field[node] >= least && field[node] < most
            && node % field.Columns % stride == 0 && node / field.Columns % stride == 0);

    private void AddPoint(DistanceField field, int node)
    {
        var at = field.PositionOf(node);
        points.Add((at.x, at.y));
    }

    private static bool IsWithin((double X, double Y) point, double x, double y, double distance) =>
        (point.X - x) * (point.X - x) + (point.Y - y) * (point.Y - y) <= distance * distance;
}
