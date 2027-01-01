using Clipper2Lib;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs.Strokes;

namespace VietnamNest.Shop.Documents;

/// <summary>The roomiest place inside a shape, for its number or name.</summary>
internal readonly record struct InnerSpot(double X, double Y, double Radius)
{
    public static InnerSpot Of(Region shape) => Of(shape, []);

    /// <param name="taken">Points, such as holes, that the text must not cover.</param>
    public static InnerSpot Of(Region shape, IReadOnlyList<PointD> taken)
    {
        if (shape.IsEmpty || shape.Width <= 0 || shape.Height <= 0)
            return new InnerSpot(shape.MinX, shape.MinY, 0);
        var field = new DistanceField(shape);
        var best = Enumerable.Range(0, field.Count).Where(node => field[node] > 0)
            .Select(node => (At: field.PositionOf(node), Room: field[node]))
            .Select(spot => (spot.At, Room: Math.Min(spot.Room, DistanceTo(taken, spot.At))))
            .DefaultIfEmpty((field.Center, 0))
            .MaxBy(spot => spot.Room);
        return new InnerSpot(best.At.x, best.At.y, best.Room);
    }

    private static double DistanceTo(IReadOnlyList<PointD> points, PointD from) => points
        .Select(point => Math.Sqrt((point.x - from.x) * (point.x - from.x) + (point.y - from.y) * (point.y - from.y)))
        .DefaultIfEmpty(double.MaxValue).Min();
}
