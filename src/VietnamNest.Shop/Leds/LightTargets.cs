using VietnamNest.Shop.Signs.Strokes;

namespace VietnamNest.Shop.Leds;

/// <summary>
/// The points of a piece that must lie near a module: the middle of every stroke, and everything at least
/// half a pitch from the edge.
/// </summary>
internal sealed class LightTargets
{
    private readonly List<(double X, double Y)> points = [];
    private readonly int[] modulesNear;

    public LightTargets(StrokeMap map, double pitch)
    {
        var field = map.Field;
        var stride = Math.Max(1, (int)(pitch / 14 / field.Step));
        var wide = Enumerable.Range(0, field.Count).Where(node => field[node] >= pitch / 2
            && node % field.Columns % stride == 0 && node / field.Columns % stride == 0);
        foreach (var node in map.Skeleton.Nodes.Union(wide))
        {
            var at = field.PositionOf(node);
            points.Add((at.x, at.y));
        }
        modulesNear = new int[points.Count];
        DarkCount = points.Count;
        // A point between two targets is at most this much further away than the nearer one.
        var between = Math.Min(0.71 * stride * field.Step, 0.1 * pitch);
        Reach = (ModuleFit.FurthestShare - 0.01) * pitch - between;
    }

    /// <summary>How far one module lights a target.</summary>
    public double Reach { get; }

    public int Count => points.Count;

    public int DarkCount { get; private set; }

    public (double X, double Y) this[int target] => points[target];

    public void Light(double x, double y)
    {
        for (var i = 0; i < points.Count; i++)
        {
            if (IsWithin(points[i], x, y, Reach) && modulesNear[i]++ == 0)
                DarkCount--;
        }
    }

    public void Reset()
    {
        Array.Clear(modulesNear);
        DarkCount = points.Count;
    }

    public bool HasDarkNear(double x, double y)
    {
        for (var i = 0; i < points.Count; i++)
        {
            if (modulesNear[i] == 0 && IsWithin(points[i], x, y, Reach))
                return true;
        }
        return false;
    }

    public int? FirstDark(HashSet<int> skipped)
    {
        for (var i = 0; i < points.Count; i++)
        {
            if (modulesNear[i] == 0 && !skipped.Contains(i))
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

    public List<(double X, double Y)> DarkWithin(double x, double y, double distance) =>
        points.Where((point, i) => modulesNear[i] == 0 && IsWithin(point, x, y, distance)).ToList();

    public List<(double X, double Y)> DarkPoints() => points.Where((_, i) => modulesNear[i] == 0).ToList();

    private static bool IsWithin((double X, double Y) point, double x, double y, double distance) =>
        (point.X - x) * (point.X - x) + (point.Y - y) * (point.Y - y) <= distance * distance;
}
