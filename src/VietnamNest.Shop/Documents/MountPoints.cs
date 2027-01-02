using Clipper2Lib;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Signs.Strokes;

namespace VietnamNest.Shop.Documents;

/// <summary>
/// Suggests where to fix each loose piece to the wall: far apart, clear of the sides and of every LED module.
/// </summary>
internal static class MountPoints
{
    public const double HoleMm = 5;

    private const double ClearOfModuleMm = 3;
    private const double LeastApartMm = 40;
    private const double ApartMm = 220;
    private const int MostPerPiece = 8;

    // From the edge of the piece to the middle of the hole: room for a screw head beside the sides.
    private static readonly double[] EdgeDistances = [14, 10, 7];

    // The template does not know the module's size, so first assume one larger than those in common use.
    private static readonly (double Length, double Width)[] ModuleSizes = [(85, 22), (75, 12)];

    /// <summary>False for panels and for flat letters that are glued on.</summary>
    public static bool AreUsed(SignBuild sign) =>
        !sign.Spec.Construction.IsPanel && sign.Spec.Construction.ReturnMaterialId is not null;

    /// <summary>The holes of one piece, in sign coordinates; none when it has no room for any.</summary>
    public static IReadOnlyList<PointD> Of(SignPiece piece, LedLayout? leds)
    {
        var field = new DistanceField(piece.Shape);
        var modules = leds?.Positions.Where(led => led.Glyph == piece.Glyph && piece.Shape.Contains(led.X, led.Y))
            .ToList() ?? [];
        var wanted = CountFor(piece.Shape);
        foreach (var size in ModuleSizes)
        {
            var boxes = modules.Select(led => new OrientedBox(led.X, led.Y, led.Radians, size.Length, size.Width))
                .ToList();
            foreach (var distance in EdgeDistances)
            {
                var room = PlacesWith(field, distance, boxes);
                if (room.Count > 0)
                    return SpreadOut(room, wanted);
            }
        }
        return [];
    }

    private static int CountFor(Region shape)
    {
        var longest = Math.Max(shape.Width, shape.Height);
        return longest < 2 * LeastApartMm ? 1 : Math.Min(MostPerPiece, 1 + (int)Math.Ceiling(longest / ApartMm));
    }

    private static List<PointD> PlacesWith(DistanceField field, double distance, List<OrientedBox> modules) =>
        Enumerable.Range(0, field.Count).Where(node => field[node] >= distance).Select(field.PositionOf)
            .Where(at => !modules.Any(module =>
                new OrientedBox(at.x, at.y, module.Radians, HoleMm, HoleMm).IsWithin(module, ClearOfModuleMm)))
            .ToList();

    /// <summary>Takes the highest place first, then always the one farthest from those taken.</summary>
    private static List<PointD> SpreadOut(List<PointD> places, int wanted)
    {
        if (wanted == 1)
        {
            var (x, y) = (places.Average(place => place.x), places.Average(place => place.y));
            return [places.MinBy(place => Squared(place, new PointD(x, y)))];
        }
        var taken = new List<PointD> { places.MaxBy(place => place.y - 0.1 * place.x) };
        while (taken.Count < wanted)
        {
            var next = places.MaxBy(place => taken.Min(other => Squared(place, other)));
            if (taken.Min(other => Squared(next, other)) < LeastApartMm * LeastApartMm)
                break;
            taken.Add(next);
        }
        return taken;
    }

    private static double Squared(PointD a, PointD b) =>
        (a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y);
}
