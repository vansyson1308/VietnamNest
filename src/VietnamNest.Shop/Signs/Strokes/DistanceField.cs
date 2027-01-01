using Clipper2Lib;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs.Strokes;

/// <summary>
/// How far every point of a grid lies from the boundary of one piece: positive inside, negative outside.
/// Strokes, their center lines and the room for LED modules are all read from it.
/// </summary>
internal sealed class DistanceField
{
    private const int NodesAcrossPiece = 80;
    private const int NodesAcrossStroke = 8;
    private const int MostNodes = 250_000;

    // Nodes kept free round the piece, so neighbors of an inside node always exist.
    private const int Border = 3;

    private readonly double left;
    private readonly double bottom;
    private readonly double[] distances;
    private readonly int[] nearest;

    public DistanceField(Region region, double largestStep = double.MaxValue)
    {
        Edges = new EdgeIndex(region);
        Step = StepFor(region, largestStep);
        Columns = (int)Math.Ceiling(region.Width / Step) + 2 * Border + 1;
        Rows = (int)Math.Ceiling(region.Height / Step) + 2 * Border + 1;
        Center = new PointD((region.MinX + region.MaxX) / 2, (region.MinY + region.MaxY) / 2);
        left = Center.x - Step * (Columns - 1) / 2;
        bottom = Center.y - Step * (Rows - 1) / 2;
        distances = new double[Columns * Rows];
        nearest = new int[Columns * Rows];
        Array.Fill(distances, double.MaxValue);
        Array.Fill(nearest, -1);
        StartFromEdges();
        Spread();
        Spread();
        SignByInside();
        Deepest = distances.Max();
    }

    public EdgeIndex Edges { get; }
    public double Step { get; }

    /// <summary>The middle of the piece's bounds, and of the grid.</summary>
    public PointD Center { get; }

    public int Columns { get; }
    public int Rows { get; }
    public int Count => distances.Length;

    /// <summary>Half the width of the widest stroke.</summary>
    public double Deepest { get; }

    public double this[int node] => distances[node];

    public PointD PositionOf(int node) =>
        new(left + node % Columns * Step, bottom + node / Columns * Step);

    public Edge NearestEdge(int node) => Edges.Edges[nearest[node]];

    public int NodeNear(double x, double y) =>
        (int)Math.Round((y - bottom) / Step) * Columns + (int)Math.Round((x - left) / Step);

    /// <summary>The direction along the edge nearest to a node; in the middle of a stroke, along the stroke.</summary>
    public double DirectionAt(int node)
    {
        var at = PositionOf(node);
        var (footX, footY) = NearestEdge(node).Nearest(at.x, at.y);
        return Math.Atan2(at.y - footY, at.x - footX) + Math.PI / 2;
    }

    /// <summary>The distance at any point, interpolated between nodes.</summary>
    public double At(double x, double y)
    {
        var (u, v) = ((x - left) / Step, (y - bottom) / Step);
        var (column, row) = ((int)Math.Floor(u), (int)Math.Floor(v));
        if (column < 0 || row < 0 || column >= Columns - 1 || row >= Rows - 1)
            return -Step;
        var (a, b) = (u - column, v - row);
        var node = row * Columns + column;
        var lower = distances[node] * (1 - a) + distances[node + 1] * a;
        var upper = distances[node + Columns] * (1 - a) + distances[node + Columns + 1] * a;
        return lower * (1 - b) + upper * b;
    }

    private static double StepFor(Region region, double largestStep)
    {
        var longest = Math.Max(region.Width, region.Height);
        var meanWidth = 2 * region.Area / region.Perimeter;
        var wanted = Math.Min(largestStep, Math.Min(longest / NodesAcrossPiece, meanWidth / NodesAcrossStroke));
        return Math.Max(wanted, Math.Sqrt(region.Width * region.Height / MostNodes) + 1e-6);
    }

    private void StartFromEdges()
    {
        for (var index = 0; index < Edges.Edges.Length; index++)
        {
            var edge = Edges.Edges[index];
            var steps = (int)Math.Ceiling(edge.Length / Step) + 1;
            for (var i = 0; i <= steps; i++)
            {
                var share = (double)i / steps;
                OfferAround(edge.Ax + (edge.Bx - edge.Ax) * share, edge.Ay + (edge.By - edge.Ay) * share, index);
            }
        }
    }

    private void OfferAround(double x, double y, int edge)
    {
        var column = (int)Math.Floor((x - left) / Step);
        var row = (int)Math.Floor((y - bottom) / Step);
        for (var r = row - 1; r <= row + 2; r++)
        {
            for (var c = column - 1; c <= column + 2; c++)
                Offer(c, r, edge);
        }
    }

    private void Offer(int column, int row, int edge)
    {
        if (column < 0 || row < 0 || column >= Columns || row >= Rows)
            return;
        var node = row * Columns + column;
        var squared = Edges.Edges[edge].SquaredDistanceTo(left + column * Step, bottom + row * Step);
        if (squared < distances[node])
            (distances[node], nearest[node]) = (squared, edge);
    }

    // Each node hears from its neighbors which edge is nearest to them, sweeping up and then down.
    private void Spread()
    {
        for (var row = 0; row < Rows; row++)
        {
            for (var column = 0; column < Columns; column++)
            {
                Hear(column, row, -1, 0);
                Hear(column, row, 0, -1);
                Hear(column, row, -1, -1);
                Hear(column, row, 1, -1);
            }
            for (var column = Columns - 1; column >= 0; column--)
                Hear(column, row, 1, 0);
        }
        for (var row = Rows - 1; row >= 0; row--)
        {
            for (var column = Columns - 1; column >= 0; column--)
            {
                Hear(column, row, 1, 0);
                Hear(column, row, 0, 1);
                Hear(column, row, 1, 1);
                Hear(column, row, -1, 1);
            }
            for (var column = 0; column < Columns; column++)
                Hear(column, row, -1, 0);
        }
    }

    private void Hear(int column, int row, int byColumns, int byRows)
    {
        var (fromColumn, fromRow) = (column + byColumns, row + byRows);
        if (fromColumn < 0 || fromRow < 0 || fromColumn >= Columns || fromRow >= Rows)
            return;
        var edge = nearest[fromRow * Columns + fromColumn];
        if (edge >= 0 && edge != nearest[row * Columns + column])
            Offer(column, row, edge);
    }

    private void SignByInside()
    {
        var crossings = new List<double>();
        for (var row = 0; row < Rows; row++)
        {
            FindCrossings(bottom + row * Step, crossings);
            var passed = 0;
            for (var column = 0; column < Columns; column++)
            {
                while (passed < crossings.Count && crossings[passed] <= left + column * Step)
                    passed++;
                var node = row * Columns + column;
                distances[node] = Math.Sqrt(distances[node]) * (passed % 2 == 1 ? 1 : -1);
            }
        }
    }

    private void FindCrossings(double y, List<double> crossings)
    {
        crossings.Clear();
        foreach (var edge in Edges.Edges)
        {
            if ((edge.Ay > y) != (edge.By > y))
                crossings.Add(edge.Ax + (edge.Bx - edge.Ax) * (y - edge.Ay) / (edge.By - edge.Ay));
        }
        crossings.Sort();
    }
}
