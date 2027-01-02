using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs.Strokes;

namespace VietnamNest.Shop.Signs;

/// <summary>Where a part's code is engraved.</summary>
internal readonly record struct CodeSpot(double X, double Y, double Radians, double Height);

/// <summary>Lines engraved for the worker who puts the letter together.</summary>
internal static class PartMarks
{
    private const double Margin = 2;
    private const double CrossLength = 12;
    private const double CrossWidth = 8;
    private const int MostPlacesTried = 600;

    // Text heights that read well, largest first.
    private static readonly double[] TextHeights = [10, 7, 5, 3.5];

    /// <summary>
    /// The largest clear place for a code on a piece, deep in the widest stroke and off every module. Null
    /// when even small text does not fit; the code is then on the printed ticket only.
    /// </summary>
    /// <param name="inset">How much smaller the part is than the piece, on each side.</param>
    public static CodeSpot? FindCodeSpot(StrokeMap map, string text, double inset, IReadOnlyList<OrientedBox> modules)
    {
        var field = map.Field;
        var margin = Margin + inset;
        foreach (var height in TextHeights)
        {
            var inside = Enumerable.Range(0, field.Count).Where(node => field[node] >= height / 2 + margin).ToList();
            var deepest = inside.Where((_, i) => i % (inside.Count / MostPlacesTried + 1) == 0)
                .OrderByDescending(node => field[node]);
            foreach (var node in deepest)
            {
                var at = field.PositionOf(node);
                foreach (var radians in DirectionsAt(field, node))
                {
                    var room = new OrientedBox(at.x, at.y, radians, EngravedText.WidthOf(text, height), height);
                    if (field.Edges.Clears(room, margin) && !modules.Any(module => room.IsWithin(module, 1)))
                        return new CodeSpot(at.x, at.y, radians, height);
                }
            }
        }
        return null;
    }

    /// <summary>A cross at the middle of a module, its long arm along the module; with the outline if asked.</summary>
    public static IEnumerable<MarkPath> OfModule(OrientedBox module, LedModule size, bool withOutline)
    {
        yield return Line(module, CrossLength / 2, 0);
        yield return Line(module, 0, CrossWidth / 2);
        if (!withOutline)
            yield break;
        var (x, y) = (size.LengthMm / 2, size.WidthMm / 2);
        yield return new MarkPath([On(module, -x, -y), On(module, x, -y), On(module, x, y), On(module, -x, y)], true);
    }

    private static MarkPath Line(OrientedBox module, double x, double y) =>
        new([On(module, -x, -y), On(module, x, y)], false);

    private static PointD On(OrientedBox module, double x, double y)
    {
        var (sin, cos) = Math.SinCos(module.Radians);
        return new PointD(module.X + x * cos - y * sin, module.Y + x * sin + y * cos);
    }

    // Level first, then along the stroke, then upright. Always readable from below or from the right.
    private static double[] DirectionsAt(DistanceField field, int node) =>
        [0, Readable(field.DirectionAt(node)), Math.PI / 2];

    public static double Readable(double radians)
    {
        var turned = radians % Math.PI;
        if (turned <= -Math.PI / 2 + 1e-9)
            return turned + Math.PI;
        return turned > Math.PI / 2 + 1e-9 ? turned - Math.PI : turned;
    }
}
