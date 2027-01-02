using System.Numerics;
using Clipper2Lib;

namespace VietnamNest.Shop.Mockups;

/// <summary>Numbers over a piece of the wall, one for each small square: what is covered, shaded or lit.</summary>
internal sealed class WallRaster
{
    private const int Strip = 64;

    private readonly float[] cells;

    private WallRaster(RectD area, double cell, int width, int height, float[] cells)
    {
        (Area, Cell, Width, Height) = (area, cell, width, height);
        this.cells = cells;
    }

    /// <summary>In millimeters on the wall; top is the smallest Y.</summary>
    public RectD Area { get; }
    public double Cell { get; }
    public int Width { get; }
    public int Height { get; }

    /// <summary>How much of each square the shapes cover, 0 to 1. The area must hold all of them.</summary>
    public static WallRaster Cover(RectD area, double cell, IEnumerable<PathsD> shapes)
    {
        var width = (int)Math.Ceiling(area.Width / cell) + 2;
        var height = (int)Math.Ceiling(area.Height / cell) + 2;
        var raster = new WallRaster(area, cell, width, height, new float[width * height]);
        foreach (var path in shapes.SelectMany(shape => shape))
        {
            for (var i = 0; i < path.Count; i++)
                raster.AddEdge(path[i], path[(i + 1) % path.Count]);
        }
        Parallel.For(0, height, raster.SumRow);
        return raster;
    }

    /// <summary>Between the squares; zero outside.</summary>
    public float At(float x, float y)
    {
        var (column, row) = ((x - (float)Area.left) / (float)Cell - 0.5f, (y - (float)Area.top) / (float)Cell - 0.5f);
        // Written so that NaN, which a ray along the wall gives, also counts as outside.
        if (!(column >= 0 && row >= 0 && column < Width - 1 && row < Height - 1))
            return 0;
        var (left, low) = ((int)column, (int)row);
        var (right, high) = (column - left, row - low);
        var i = low * Width + left;
        var below = cells[i] + (cells[i + 1] - cells[i]) * right;
        var above = cells[i + Width] + (cells[i + Width + 1] - cells[i + Width]) * right;
        return below + (above - below) * high;
    }

    /// <summary>Spreads every value into a soft spot of this size, keeping the sum.</summary>
    public WallRaster Blur(double sigmaMm)
    {
        var result = (float[])cells.Clone();
        var spare = new float[cells.Length];
        foreach (var radius in BoxesFor(sigmaMm / Cell).Where(radius => radius > 0))
        {
            Parallel.For(0, Height, row => AverageRow(result, spare, row, radius));
            Parallel.For(0, (Width + Strip - 1) / Strip, strip => AverageColumns(spare, result, strip, radius));
        }
        return With(result);
    }

    /// <summary>
    /// The shade of something solid that stands from one height to another out of the wall, under light that
    /// moves its shade this far for each millimeter of height.
    /// </summary>
    public WallRaster Shade(double fromMm, double toMm, double dx, double dy)
    {
        var longest = Math.Max(Math.Abs(dx), Math.Abs(dy)) * (toMm - fromMm) / Cell;
        var steps = (int)Math.Ceiling(longest) + 1;
        var moves = Enumerable.Range(0, steps).Select(i =>
        {
            var height = fromMm + (steps == 1 ? 0 : (toMm - fromMm) * i / (steps - 1));
            return (X: (int)Math.Round(dx * height / Cell), Y: (int)Math.Round(dy * height / Cell));
        }).Distinct().ToList();
        var result = new float[cells.Length];
        Parallel.For(0, Height, row =>
        {
            var target = result.AsSpan(row * Width, Width);
            foreach (var (x, y) in moves)
            {
                if (row - y < 0 || row - y >= Height || Math.Abs(x) >= Width)
                    continue;
                var source = cells.AsSpan((row - y) * Width, Width);
                KeepLarger(x >= 0 ? target[x..] : target[..^(-x)], x >= 0 ? source[..^x] : source[(-x)..]);
            }
        });
        return With(result);
    }

    public WallRaster Larger(WallRaster other)
    {
        var result = (float[])cells.Clone();
        KeepLarger(result, other.cells);
        return With(result);
    }

    public WallRaster Times(float factor) => With(Array.ConvertAll(cells, value => value * factor));

    public WallRaster Plus(WallRaster other)
    {
        var result = new float[cells.Length];
        for (var i = 0; i < result.Length; i++)
            result[i] = cells[i] + other.cells[i];
        return With(result);
    }

    private WallRaster With(float[] values) => new(Area, Cell, Width, Height, values);

    private static void KeepLarger(Span<float> target, ReadOnlySpan<float> source)
    {
        var i = 0;
        for (; i <= target.Length - Vector<float>.Count; i += Vector<float>.Count)
            Vector.Max(new Vector<float>(target[i..]), new Vector<float>(source[i..])).CopyTo(target[i..]);
        for (; i < target.Length; i++)
            target[i] = Math.Max(target[i], source[i]);
    }

    /// <summary>Three box averages in a row come close to a bell curve of the same spread.</summary>
    private static int[] BoxesFor(double sigma)
    {
        const int count = 3;
        var ideal = Math.Sqrt(12 * sigma * sigma / count + 1);
        var narrow = (int)Math.Floor(ideal);
        if (narrow % 2 == 0)
            narrow--;
        var narrowCount = (int)Math.Round((12 * sigma * sigma - count * narrow * narrow - 4 * count * narrow
            - 3 * count) / (-4.0 * narrow - 4));
        return Enumerable.Range(0, count).Select(i => (i < narrowCount ? narrow : narrow + 2) / 2).ToArray();
    }

    private void AverageRow(float[] from, float[] to, int row, int radius)
    {
        var start = row * Width;
        var share = 1f / (2 * radius + 1);
        var sum = 0.0;
        for (var i = 0; i < Math.Min(radius, Width); i++)
            sum += from[start + i];
        for (var i = 0; i < Width; i++)
        {
            if (i + radius < Width)
                sum += from[start + i + radius];
            if (i - radius - 1 >= 0)
                sum -= from[start + i - radius - 1];
            to[start + i] = (float)sum * share;
        }
    }

    private void AverageColumns(float[] from, float[] to, int strip, int radius)
    {
        var left = strip * Strip;
        var count = Math.Min(Strip, Width - left);
        var share = 1f / (2 * radius + 1);
        var sums = new double[count];
        for (var row = -radius; row < Height; row++)
        {
            var (next, last) = (row + radius, row - radius - 1);
            for (var i = 0; i < count; i++)
            {
                if (next < Height)
                    sums[i] += from[next * Width + left + i];
                if (last >= 0)
                    sums[i] -= from[last * Width + left + i];
                if (row >= 0)
                    to[row * Width + left + i] = (float)sums[i] * share;
            }
        }
    }

    /// <summary>
    /// Notes what one edge covers to its right, exact to the part of a square, so that adding up a row gives
    /// the share of every square that is inside.
    /// </summary>
    private void AddEdge(PointD from, PointD to)
    {
        var (x0, y0) = ((from.x - Area.left) / Cell, (from.y - Area.top) / Cell);
        var (x1, y1) = ((to.x - Area.left) / Cell, (to.y - Area.top) / Cell);
        if (y0 == y1)
            return;
        var direction = y0 < y1 ? 1 : -1;
        if (direction < 0)
            (x0, y0, x1, y1) = (x1, y1, x0, y0);
        var slope = (x1 - x0) / (y1 - y0);
        for (var row = (int)y0; row < Math.Min(Height, (int)Math.Ceiling(y1)); row++)
        {
            var (low, high) = (Math.Max(y0, row), Math.Min(y1, row + 1));
            var (a, b) = (x0 + (low - y0) * slope, x0 + (high - y0) * slope);
            AddPiece(row * Width, Math.Min(a, b), Math.Max(a, b), (high - low) * direction);
        }
    }

    /// <summary>One edge within one row, from left to right, covering this much height.</summary>
    private void AddPiece(int start, double left, double right, double height)
    {
        var first = (int)left;
        if (right <= first + 1)
        {
            var uncovered = (left + right) / 2 - first;
            cells[start + first] += (float)(height * (1 - uncovered));
            cells[start + first + 1] += (float)(height * uncovered);
            return;
        }
        var before = 0.0;
        for (var column = first; column < right; column++)
        {
            var covered = CoveredUpTo(column + 1) - CoveredUpTo(column);
            cells[start + column] += (float)(height * (covered - before));
            before = covered;
        }
        cells[start + (int)Math.Ceiling(right)] += (float)(height * (1 - before));

        // What lies right of the edge, added up from the left.
        double CoveredUpTo(double x) => x <= left ? 0
            : x >= right ? (right - left) / 2 + x - right
            : (x - left) * (x - left) / (2 * (right - left));
    }

    private void SumRow(int row)
    {
        var sum = 0.0;
        for (var i = row * Width; i < (row + 1) * Width; i++)
        {
            sum += cells[i];
            cells[i] = (float)Math.Min(1, Math.Abs(sum));
        }
    }
}
