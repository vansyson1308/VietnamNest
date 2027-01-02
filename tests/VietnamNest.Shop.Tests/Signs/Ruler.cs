using Clipper2Lib;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Tests.Signs;

/// <summary>Measures shapes the slow and plain way, sharing no code with what the tests check.</summary>
internal static class Ruler
{
    /// <summary>The distance to the nearest boundary and the point on it.</summary>
    public static (double Distance, double X, double Y) ToEdge(Region shape, double x, double y)
    {
        var best = (Distance: double.MaxValue, X: 0.0, Y: 0.0);
        foreach (var (a, b) in Edges(shape))
        {
            var length = (b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y);
            var share = length == 0 ? 0 : ((x - a.x) * (b.x - a.x) + (y - a.y) * (b.y - a.y)) / length;
            share = Math.Min(1, Math.Max(0, share));
            var (px, py) = (a.x + share * (b.x - a.x), a.y + share * (b.y - a.y));
            var distance = Math.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
            if (distance < best.Distance)
                best = (distance, px, py);
        }
        return best;
    }

    public static IEnumerable<(PointD From, PointD To)> Edges(Region shape) =>
        shape.Paths.SelectMany(path => path.Select((point, i) => (point, path[(i + 1) % path.Count])));

    /// <summary>Points along every boundary, at most this far apart.</summary>
    public static IEnumerable<PointD> AlongEdges(Region shape, double apart)
    {
        foreach (var (a, b) in Edges(shape))
        {
            var count = 1 + (int)(Math.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y)) / apart);
            for (var i = 0; i < count; i++)
                yield return new PointD(a.x + (b.x - a.x) * i / count, a.y + (b.y - a.y) * i / count);
        }
    }

    /// <summary>
    /// The points that have to be lit: half a pitch or more from the edge, or in the middle between two
    /// edges that face each other.
    /// </summary>
    public static IEnumerable<PointD> PointsToLight(Region shape, double pitch, double step)
    {
        for (var x = shape.MinX + step / 2; x < shape.MaxX; x += step)
        {
            for (var y = shape.MinY + step / 2; y < shape.MaxY; y += step)
            {
                if (!shape.Contains(x, y))
                    continue;
                var (distance, edgeX, edgeY) = ToEdge(shape, x, y);
                if (distance >= pitch / 2 || (distance > 3 && IsMidStroke(shape, x, y, distance, edgeX, edgeY)))
                    yield return new PointD(x, y);
            }
        }
    }

    // Walking away from the nearest edge, another edge comes at the same distance, and there only.
    private static bool IsMidStroke(Region shape, double x, double y, double distance, double edgeX, double edgeY)
    {
        var (dx, dy) = ((x - edgeX) / distance, (y - edgeY) / distance);
        return shape.Contains(x + 0.9 * distance * dx, y + 0.9 * distance * dy)
            && !shape.Contains(x + 1.1 * distance * dx, y + 1.1 * distance * dy)
            && ToEdge(shape, x + 0.5 * distance * dx, y + 0.5 * distance * dy).Distance < 0.62 * distance;
    }
}
