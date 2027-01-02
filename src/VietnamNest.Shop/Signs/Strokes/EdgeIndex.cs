using Clipper2Lib;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs.Strokes;

/// <summary>A region's boundary in a grid of buckets. Not safe to share between threads.</summary>
internal sealed class EdgeIndex
{
    private const int CellsAcross = 64;

    private readonly List<int>[] buckets;
    private readonly int[] lastQuery;
    private readonly double cell;
    private readonly int columns;
    private readonly int rows;
    private int query;

    public EdgeIndex(Region region)
    {
        Edges = EdgesOf(region);
        (MinX, MinY, Width, Height) = (region.MinX, region.MinY, region.Width, region.Height);
        cell = Math.Max(Math.Max(Width, Height) / CellsAcross, 1e-6);
        columns = (int)(Width / cell) + 1;
        rows = (int)(Height / cell) + 1;
        buckets = new List<int>[columns * rows];
        lastQuery = new int[Edges.Length];
        for (var i = 0; i < Edges.Length; i++)
            Insert(i);
    }

    public Edge[] Edges { get; }
    public double MinX { get; }
    public double MinY { get; }
    public double Width { get; }
    public double Height { get; }

    /// <summary>True when no boundary comes closer to the box than the clearance.</summary>
    public bool Clears(in OrientedBox box, double clearance)
    {
        var reach = box.Reach + clearance;
        var limit = clearance * clearance - 1e-9;
        query++;
        var (left, right) = (Column(box.X - reach), Column(box.X + reach));
        var (bottom, top) = (Row(box.Y - reach), Row(box.Y + reach));
        for (var row = bottom; row <= top; row++)
        {
            for (var column = left; column <= right; column++)
            {
                if (buckets[row * columns + column] is { } bucket && !Clears(bucket, box, limit))
                    return false;
            }
        }
        return true;
    }

    /// <summary>True when a boundary runs between two points.</summary>
    public bool CrossesBetween(PointD from, PointD to)
    {
        var (left, right) = (Column(Math.Min(from.x, to.x)), Column(Math.Max(from.x, to.x)));
        var (bottom, top) = (Row(Math.Min(from.y, to.y)), Row(Math.Max(from.y, to.y)));
        for (var row = bottom; row <= top; row++)
        {
            for (var column = left; column <= right; column++)
            {
                if (buckets[row * columns + column] is { } bucket
                    && bucket.Exists(index => Edges[index].Crosses(from, to)))
                    return true;
            }
        }
        return false;
    }

    private bool Clears(List<int> bucket, in OrientedBox box, double limit)
    {
        foreach (var index in bucket)
        {
            if (lastQuery[index] == query)
                continue;
            lastQuery[index] = query;
            var squared = box.SquaredDistanceTo(Edges[index]);
            if (squared < limit || squared == 0)
                return false;
        }
        return true;
    }

    private void Insert(int index)
    {
        var edge = Edges[index];
        var (left, right) = (Column(Math.Min(edge.Ax, edge.Bx)), Column(Math.Max(edge.Ax, edge.Bx)));
        var (bottom, top) = (Row(Math.Min(edge.Ay, edge.By)), Row(Math.Max(edge.Ay, edge.By)));
        for (var row = bottom; row <= top; row++)
        {
            for (var column = left; column <= right; column++)
                (buckets[row * columns + column] ??= []).Add(index);
        }
    }

    private int Column(double x) => Math.Clamp((int)Math.Floor((x - MinX) / cell), 0, columns - 1);

    private int Row(double y) => Math.Clamp((int)Math.Floor((y - MinY) / cell), 0, rows - 1);

    private static Edge[] EdgesOf(Region region)
    {
        var edges = new List<Edge>();
        foreach (var path in region.Paths)
        {
            for (var i = 0; i < path.Count; i++)
            {
                var (a, b) = (path[i], path[(i + 1) % path.Count]);
                edges.Add(new Edge(a.x, a.y, b.x, b.y));
            }
        }
        return [.. edges];
    }
}
