using System.Numerics;

namespace VietnamNest.Shop.Signs.Strokes;

/// <summary>
/// The center lines of a piece's strokes, one node wide. Ends stop where the stroke stops being a stroke,
/// so square corners and blunt ends grow no side branches.
/// </summary>
internal sealed class StrokeSkeleton
{
    // Steepest average slope of the distance field that still counts as the middle of a stroke: between
    // two parallel edges it is zero, on the bisector of a square corner 0.71.
    private const double RidgeSlope = 0.4;

    // Closer to the edge than this many grid steps the slope cannot be read.
    private const double ShallowestRidge = 0.75;

    private static readonly bool[] Removable = FindRemovable();

    private readonly DistanceField field;
    private readonly bool[] on;
    private readonly bool[] ridge;
    private readonly int[] around;

    public StrokeSkeleton(DistanceField field)
    {
        this.field = field;
        on = new bool[field.Count];
        ridge = new bool[field.Count];
        var up = field.Columns;
        around = [1, up + 1, up, up - 1, -1, -up - 1, -up, 1 - up];
        var inside = FindInside();
        Thin(inside, keepRidges: true);
        Thin(inside, keepRidges: false);
        Nodes = [.. inside.Where(node => on[node]).Order()];
    }

    public IReadOnlyList<int> Nodes { get; }

    /// <summary>Neighbors along the line: a diagonal step is left out when two square steps say the same.</summary>
    public List<int> LinksOf(int node)
    {
        var links = new List<int>(4);
        for (var i = 0; i < 8; i++)
        {
            var isShortcut = i % 2 == 1 && (on[node + around[i - 1]] || on[node + around[(i + 1) % 8]]);
            if (on[node + around[i]] && !isShortcut && !CrossesEdge(node, node + around[i]))
                links.Add(node + around[i]);
        }
        return links;
    }

    // A cut thinner than the grid can lie between two nodes that are both inside. Neither need have an edge of
    // that cut as its nearest one, but both are then close to some edge.
    private bool CrossesEdge(int node, int next) =>
        Math.Min(field[node], field[next]) <= field.Step
        && field.Edges.CrossesBetween(field.PositionOf(node), field.PositionOf(next));

    private List<int> FindInside()
    {
        var inside = new List<int>();
        for (var node = 0; node < field.Count; node++)
        {
            if (field[node] <= 0)
                continue;
            on[node] = true;
            ridge[node] = field[node] >= ShallowestRidge * field.Step && SlopeAt(node) <= RidgeSlope;
            inside.Add(node);
        }
        inside.Sort((a, b) => field[a] == field[b] ? a.CompareTo(b) : field[a].CompareTo(field[b]));
        return inside;
    }

    private double SlopeAt(int node)
    {
        var across = field[node + 2] - field[node - 2];
        var upward = field[node + 2 * field.Columns] - field[node - 2 * field.Columns];
        return Math.Sqrt(across * across + upward * upward) / (4 * field.Step);
    }

    // Peels nodes from the edge inward while what is left stays in one piece.
    private void Thin(List<int> inside, bool keepRidges)
    {
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var node in inside)
            {
                if (!on[node] || (keepRidges && ridge[node]) || !MayGo(node, keepRidges))
                    continue;
                on[node] = false;
                changed = true;
            }
        }
    }

    private bool MayGo(int node, bool keepRidges)
    {
        var mask = MaskAt(node);
        if (!Removable[mask])
            return false;
        var neighbors = BitOperations.PopCount((uint)mask);
        if (keepRidges)
            return neighbors > 0;
        // The corner of a ridge two nodes wide has two neighbors; taking it would peel the whole ridge away.
        return neighbors > 2 || (neighbors == 2 && !ridge[node]);
    }

    private int MaskAt(int node)
    {
        var mask = 0;
        for (var i = 0; i < 8; i++)
        {
            if (on[node + around[i]])
                mask |= 1 << i;
        }
        return mask;
    }

    // A node may go when it is on the edge and its neighbors stay connected without it.
    private static bool[] FindRemovable()
    {
        var removable = new bool[256];
        for (var mask = 0; mask < 256; mask++)
        {
            var groups = 0;
            for (var i = 0; i < 8; i += 2)
            {
                if (!Has(mask, i) && (Has(mask, i + 1) || Has(mask, i + 2)))
                    groups++;
            }
            removable[mask] = groups == 1;
        }
        return removable;
    }

    private static bool Has(int mask, int direction) => (mask >> (direction % 8) & 1) == 1;
}
