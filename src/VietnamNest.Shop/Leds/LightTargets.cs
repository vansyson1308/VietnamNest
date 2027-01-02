using VietnamNest.Shop.Signs.Strokes;

namespace VietnamNest.Shop.Leds;

/// <summary>
/// The points of a piece that must lie near a module: the middle of every stroke, and everything at least
/// half a pitch from the edge. Points closer to the edge, as in the tips of a star, may lie a little further
/// from the middle of a module. Once those are lit the edge itself is added: no point of it may lie too far
/// from the body of a module.
/// </summary>
internal sealed class LightTargets
{
    private readonly List<(double X, double Y)> points = [];
    private readonly List<int> modulesNear = [];
    private readonly int middleCount;
    private readonly double edgeReach;
    private readonly double pitch;
    private readonly EdgeIndex outline;
    private int firstOnOutline = int.MaxValue;
    private double outlineReach;
    private readonly NearbyGrid grid;

    public LightTargets(StrokeMap map, double pitch)
    {
        var field = map.Field;
        (this.pitch, outline) = (pitch, field.Edges);
        var stride = Math.Max(1, (int)(pitch / 14 / field.Step));
        foreach (var node in map.Skeleton.Nodes.Union(NodesBetween(field, pitch / 2, double.MaxValue, stride)))
            AddPoint(field, node);
        middleCount = points.Count;
        foreach (var node in NodesBetween(field, pitch / 4, pitch / 2, 2 * stride))
            AddPoint(field, node);
        // A point between two targets is at most this much further away than the nearer one.
        var between = Math.Min(0.71 * stride * field.Step, 0.1 * pitch);
        Reach = (ModuleFit.FurthestShare - 0.01) * pitch - between;
        edgeReach = pitch - 2 * between;
        LongestReach = Math.Max(Reach, edgeReach);
        grid = new NearbyGrid(pitch);
        Watch(0);
    }

    /// <summary>How far one module lights a target in the middle of a stroke.</summary>
    public double Reach { get; }

    /// <summary>The same for the target furthest from the middle of its module.</summary>
    public double LongestReach { get; private set; }

    public int Count => points.Count;

    public int DarkCount { get; private set; }

    public (double X, double Y) this[int target] => points[target];

    public bool IsOnOutline(int target) => target >= firstOnOutline;

    /// <summary>How far from a target the middle of a module that lights it can be.</summary>
    public double ReachOf(int target) => target < middleCount ? Reach : IsOnOutline(target) ? LongestReach : edgeReach;

    public bool Lights(in OrientedBox module, int target) => IsOnOutline(target)
        ? module.DistanceTo(points[target].X, points[target].Y) <= outlineReach
        : IsWithin(points[target], module.X, module.Y, ReachOf(target));

    /// <summary>Adds the edge of the piece, its corners included. Modules laid before have to light it anew.</summary>
    public void AddOutline(double moduleReach)
    {
        firstOnOutline = points.Count;
        var apart = pitch / 14;
        foreach (var edge in outline.Edges)
        {
            var steps = Math.Max(1, (int)Math.Ceiling(edge.Length / apart));
            points.AddRange(Enumerable.Range(0, steps).Select(i => (double)i / steps)
                .Select(share => (edge.Ax + (edge.Bx - edge.Ax) * share, edge.Ay + (edge.By - edge.Ay) * share)));
        }
        outlineReach = ModuleFit.FurthestShare * pitch - apart / 2;
        LongestReach = Math.Max(LongestReach, outlineReach + moduleReach);
        Watch(firstOnOutline);
    }

    /// <summary>Every point of the grid between the edge and the targets half a pitch from it.</summary>
    public static IEnumerable<(double X, double Y)> PointsInsideEdge(DistanceField field, double pitch) =>
        NodesBetween(field, 0, pitch / 2, 1).Select(field.PositionOf).Select(at => (at.x, at.y));

    /// <summary>Adds points to treat as the edge. Modules laid before have to light everything anew.</summary>
    public void AddToOutline(IReadOnlyList<(double X, double Y)> more)
    {
        var from = points.Count;
        points.AddRange(more);
        Watch(from);
    }

    public void Light(in OrientedBox module)
    {
        foreach (var i in grid.Around(module.X, module.Y, LongestReach))
        {
            if (Lights(module, i) && modulesNear[i]++ == 0)
                DarkCount--;
        }
    }

    public void Reset()
    {
        for (var i = 0; i < modulesNear.Count; i++)
            modulesNear[i] = 0;
        DarkCount = points.Count;
    }

    public bool HasDarkNear(OrientedBox module) => grid.Around(module.X, module.Y, LongestReach)
        .Any(i => modulesNear[i] == 0 && Lights(module, i));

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

    /// <summary>The dark targets within a distance.</summary>
    public List<int> DarkWithin(double x, double y, double distance) => grid.Around(x, y, distance)
        .Where(i => modulesNear[i] == 0 && IsWithin(points[i], x, y, distance)).ToList();

    public IEnumerable<int> DarkOnes() => Enumerable.Range(0, points.Count).Where(IsDark);

    private void Watch(int from)
    {
        for (var i = from; i < points.Count; i++)
        {
            grid.Add(i, points[i].X, points[i].Y);
            modulesNear.Add(0);
        }
        DarkCount = points.Count;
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
