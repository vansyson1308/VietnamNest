using Clipper2Lib;

namespace VietnamNest.Shop.Importing;

/// <summary>
/// Finds the segments near a place without looking at all of them. Not for use by two threads at once.
/// </summary>
internal sealed class SegmentGrid
{
    private const int MostCellsAcross = 1024;

    private readonly Dictionary<long, List<int>> cells = [];
    private readonly List<int> seen = [];
    private readonly double left;
    private readonly double bottom;
    private readonly double size;
    private int visit;

    /// <param name="bounds">Roughly where the segments lie; ones outside still work.</param>
    /// <param name="expected">About how many will be added.</param>
    public SegmentGrid(RectD bounds, int expected)
    {
        var extent = Math.Max(bounds.right - bounds.left, bounds.bottom - bounds.top);
        var across = Math.Clamp(Math.Sqrt(Math.Max(1, expected)) * 2, 8, MostCellsAcross);
        left = bounds.left;
        bottom = bounds.top;
        size = Math.Max(extent / across, 1e-3);
    }

    public void Add(int index, PointD a, PointD b)
    {
        while (seen.Count <= index)
            seen.Add(0);
        ForCells(a, b, 0, key =>
        {
            if (!cells.TryGetValue(key, out var list))
                cells.Add(key, list = []);
            list.Add(index);
        });
    }

    /// <summary>Every segment that may come within a distance of segment ab, each once.</summary>
    public void Near(PointD a, PointD b, double distance, List<int> found)
    {
        found.Clear();
        visit++;
        ForCells(a, b, distance, key =>
        {
            if (!cells.TryGetValue(key, out var list))
                return;
            foreach (var index in list)
            {
                if (seen[index] == visit)
                    continue;
                seen[index] = visit;
                found.Add(index);
            }
        });
    }

    // Column by column, so that a long slanted segment does not fill the whole box round it.
    private void ForCells(PointD a, PointD b, double pad, Action<long> use)
    {
        if (a.x > b.x)
            (a, b) = (b, a);
        var (first, last) = (Cell(a.x - pad - left), Cell(b.x + pad - left));
        var slope = b.x - a.x < 1e-12 ? 0 : (b.y - a.y) / (b.x - a.x);
        for (var column = first; column <= last; column++)
        {
            var from = Math.Clamp(left + column * size - pad, a.x, b.x);
            var to = Math.Clamp(left + (column + 1) * size + pad, a.x, b.x);
            var (low, high) = slope == 0
                ? (Math.Min(a.y, b.y), Math.Max(a.y, b.y))
                : (a.y + (from - a.x) * slope, a.y + (to - a.x) * slope);
            if (low > high)
                (low, high) = (high, low);
            var (bottomRow, topRow) = (Cell(low - pad - bottom), Cell(high + pad - bottom));
            for (var row = bottomRow; row <= topRow; row++)
                use(((long)column << 32) ^ (uint)row);
        }
    }

    private int Cell(double offset) => (int)Math.Clamp(Math.Floor(offset / size), -1e9, 1e9);
}
