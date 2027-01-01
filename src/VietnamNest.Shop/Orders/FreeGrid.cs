using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Orders;

/// <summary>A block of cells: first column and row, and how many of each.</summary>
internal sealed record CellBox(int Column, int Row, int Columns, int Rows);

/// <summary>Free cells to keep as one piece: a block, or for an L a block with one corner missing.</summary>
internal sealed record CellShape(CellBox Bounds, CellBox? Notch);

/// <summary>The shortest side of a usable piece, in whole cells.</summary>
internal sealed record CellLimits(int Columns, int Rows)
{
    public CellLimits(FreeGrid grid, double sideMm)
        : this(CellsIn(sideMm, grid.CellWidth), CellsIn(sideMm, grid.CellHeight))
    {
    }

    private static int CellsIn(double sideMm, double cellMm) => Math.Max(1, (int)Math.Ceiling(sideMm / cellMm - 1e-9));
}

/// <summary>
/// The sheet as small cells that are free only when no part comes near any of their area, so every
/// block of free cells is really empty. Cells fit the sheet exactly, edges included.
/// </summary>
internal sealed class FreeGrid
{
    private const double LargestCellMm = 5;
    private const double OnBorderMm = 1e-6;

    private readonly bool[,] blocked;

    private FreeGrid(double length, double width)
    {
        Columns = Math.Max(1, (int)Math.Ceiling(length / LargestCellMm - 1e-9));
        Rows = Math.Max(1, (int)Math.Ceiling(width / LargestCellMm - 1e-9));
        CellWidth = length / Columns;
        CellHeight = width / Rows;
        blocked = new bool[Columns, Rows];
    }

    public int Columns { get; }
    public int Rows { get; }
    public double CellWidth { get; }
    public double CellHeight { get; }

    public static FreeGrid Of(CutSheet sheet, double clearanceMm)
    {
        var grid = new FreeGrid(sheet.Stock.LengthMm, sheet.Stock.WidthMm);
        var parts = Region.UnionAll(sheet.Parts.Select(part => part.OnSheet())).Offset(clearanceMm);
        grid.BlockWhere(parts, inside: true);
        if (sheet.Stock.Outline is { } outline)
            grid.BlockWhere(outline, inside: false);
        return grid;
    }

    public double AreaOf(CellShape shape) => AreaOf(shape.Bounds) - (shape.Notch is null ? 0 : AreaOf(shape.Notch));

    public Region ToRegion(CellShape shape) => shape.Notch is null
        ? ToRegion(shape.Bounds)
        : ToRegion(shape.Bounds).Subtract(ToRegion(shape.Notch));

    /// <summary>Takes a kept shape out of the free cells. A notch is left as it was.</summary>
    public void Block(CellShape shape)
    {
        var box = shape.Bounds;
        for (var column = box.Column; column < box.Column + box.Columns; column++)
        {
            for (var row = box.Row; row < box.Row + box.Rows; row++)
                blocked[column, row] |= shape.Notch is not { } notch || !Holds(notch, column, row);
        }
    }

    private static bool Holds(CellBox box, int column, int row) => column >= box.Column
        && column < box.Column + box.Columns && row >= box.Row && row < box.Row + box.Rows;

    private double AreaOf(CellBox box) => box.Columns * CellWidth * box.Rows * CellHeight;

    private Region ToRegion(CellBox box) => Region.Rectangle(box.Column * CellWidth, box.Row * CellHeight,
        box.Columns * CellWidth, box.Rows * CellHeight);

    /// <summary>The largest free rectangle whose sides both reach the limits.</summary>
    public CellShape? LargestRectangle(CellLimits least)
    {
        CellBox? best = null;
        var heights = new int[Columns + 1];
        for (var row = 0; row < Rows; row++)
        {
            for (var column = 0; column < Columns; column++)
                heights[column] = blocked[column, row] ? 0 : heights[column] + 1;
            foreach (var box in TallestBlocksEndingAt(row, heights))
            {
                if (box.Columns >= least.Columns && box.Rows >= least.Rows
                    && (best is null || (long)box.Columns * box.Rows > (long)best.Columns * best.Rows))
                    best = box;
            }
        }
        return best is null ? null : new CellShape(best, null);
    }

    /// <summary>The largest L with its outer corner on a corner of the sheet, or null.</summary>
    public CellShape? LargestL(CellLimits least)
    {
        CellShape? best = null;
        var bestCells = 0L;
        foreach (var (fromRight, fromTop) in new[] { (false, false), (true, false), (false, true), (true, true) })
        {
            var reach = ReachFromCorner(fromRight, fromTop);
            for (var wide = 2 * least.Columns; wide <= Columns && reach[wide - 1] >= least.Rows; wide++)
            {
                for (var narrow = least.Columns; narrow <= wide - least.Columns; narrow++)
                {
                    var extra = reach[narrow - 1] - reach[wide - 1];
                    var cells = (long)wide * reach[wide - 1] + (long)narrow * extra;
                    if (extra < least.Rows || cells <= bestCells)
                        continue;
                    bestCells = cells;
                    best = new CellShape(AtCorner(0, 0, wide, reach[narrow - 1]),
                        AtCorner(narrow, reach[wide - 1], wide - narrow, extra));
                }
            }

            CellBox AtCorner(int column, int row, int columns, int rows) => new(
                fromRight ? Columns - column - columns : column, fromTop ? Rows - row - rows : row, columns, rows);
        }
        return best;
    }

    /// <summary>For each count of columns from a corner, how many rows from it are free across all of them.</summary>
    private int[] ReachFromCorner(bool fromRight, bool fromTop)
    {
        var reach = new int[Columns];
        var least = Rows;
        for (var i = 0; i < Columns; i++)
        {
            var column = fromRight ? Columns - 1 - i : i;
            var free = 0;
            while (free < least && !blocked[column, fromTop ? Rows - 1 - free : free])
                free++;
            reach[i] = least = free;
        }
        return reach;
    }

    /// <summary>Every block ending at this row that cannot grow sideways or back. The last height is a stop.</summary>
    private static IEnumerable<CellBox> TallestBlocksEndingAt(int row, int[] heights)
    {
        var open = new Stack<int>();
        for (var column = 0; column < heights.Length; column++)
        {
            while (open.Count > 0 && heights[open.Peek()] >= heights[column])
            {
                var height = heights[open.Pop()];
                var first = open.Count == 0 ? 0 : open.Peek() + 1;
                if (height > 0)
                    yield return new CellBox(first, row - height + 1, column - first, height);
            }
            open.Push(column);
        }
    }

    /// <summary>Blocks the cells a region's edges cross, and those inside (or outside) it.</summary>
    private void BlockWhere(Region region, bool inside)
    {
        foreach (var path in region.Paths)
        {
            for (var i = 0; i < path.Count; i++)
                BlockEdge(path[i], path[(i + 1) % path.Count]);
        }
        for (var row = 0; row < Rows; row++)
            BlockRow(row, Crossings(region, (row + 0.5) * CellHeight), inside);
    }

    private void BlockRow(int row, List<double> crossings, bool inside)
    {
        var passed = 0;
        for (var column = 0; column < Columns; column++)
        {
            while (passed < crossings.Count && crossings[passed] <= (column + 0.5) * CellWidth)
                passed++;
            if (passed % 2 == 1 == inside)
                blocked[column, row] = true;
        }
    }

    private static List<double> Crossings(Region region, double y)
    {
        var crossings = new List<double>();
        foreach (var path in region.Paths)
        {
            for (var i = 0; i < path.Count; i++)
            {
                var (a, b) = (path[i], path[(i + 1) % path.Count]);
                if (a.y <= y != b.y <= y)
                    crossings.Add(a.x + (y - a.y) / (b.y - a.y) * (b.x - a.x));
            }
        }
        crossings.Sort();
        return crossings;
    }

    /// <summary>An edge lying exactly between two cells touches neither.</summary>
    private void BlockEdge(PointD a, PointD b)
    {
        var (low, high) = a.y <= b.y ? (a, b) : (b, a);
        var (firstRow, lastRow) = CellsTouched(low.y, high.y, CellHeight, Rows);
        for (var row = firstRow; row <= lastRow; row++)
        {
            var from = XAt(Math.Max(low.y, row * CellHeight));
            var to = XAt(Math.Min(high.y, (row + 1) * CellHeight));
            var (firstColumn, lastColumn) = low.y == high.y
                ? CellsTouched(Math.Min(a.x, b.x), Math.Max(a.x, b.x), CellWidth, Columns)
                : CellsTouched(Math.Min(from, to), Math.Max(from, to), CellWidth, Columns);
            for (var column = firstColumn; column <= lastColumn; column++)
                blocked[column, row] = true;
        }

        double XAt(double y) => low.y == high.y
            ? low.x
            : low.x + Math.Clamp((y - low.y) / (high.y - low.y), 0, 1) * (high.x - low.x);
    }

    private static (int First, int Last) CellsTouched(double from, double to, double cell, int count) =>
        (Math.Max(0, (int)Math.Floor((from + OnBorderMm) / cell)),
            Math.Min(count - 1, (int)Math.Ceiling((to - OnBorderMm) / cell) - 1));
}
