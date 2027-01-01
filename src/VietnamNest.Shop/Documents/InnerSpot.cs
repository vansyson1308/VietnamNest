using Clipper2Lib;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs.Strokes;

namespace VietnamNest.Shop.Documents;

/// <summary>The roomiest place inside a shape, for its number.</summary>
internal readonly record struct InnerSpot(double X, double Y, double Radius)
{
    private const int MostPlacesTried = 800;

    // A hole is marked with a cross this wide.
    private const double HoleRoom = 18;

    /// <summary>Clear space kept between text and the edges or holes round it.</summary>
    private const double TextMargin = 2;

    public static InnerSpot Of(Region shape)
    {
        if (shape.IsEmpty || shape.Width <= 0 || shape.Height <= 0)
            return new InnerSpot(shape.MinX, shape.MinY, 0);
        var field = new DistanceField(shape);
        var node = Enumerable.Range(0, field.Count).MaxBy(node => field[node]);
        var at = field.PositionOf(node);
        return new InnerSpot(at.x, at.y, Math.Max(0, field[node]));
    }

    /// <summary>The middle of a level text that lies inside a shape and off its holes; null when none fits.</summary>
    public static PointD? ForText(Region shape, double width, double height, IReadOnlyList<PointD> holes)
    {
        if (width > shape.Width || height > shape.Height)
            return null;
        var field = new DistanceField(shape);
        var inside = Enumerable.Range(0, field.Count).Where(node => field[node] >= height / 2 + TextMargin).ToList();
        foreach (var node in inside.Where((_, i) => i % (inside.Count / MostPlacesTried + 1) == 0)
            .OrderByDescending(node => field[node]))
        {
            var at = field.PositionOf(node);
            var box = new OrientedBox(at.x, at.y, 0, width, height);
            if (field.Edges.Clears(box, TextMargin) && !holes.Any(hole =>
                new OrientedBox(hole.x, hole.y, 0, HoleRoom, HoleRoom).IsWithin(box, TextMargin)))
                return at;
        }
        return null;
    }
}
