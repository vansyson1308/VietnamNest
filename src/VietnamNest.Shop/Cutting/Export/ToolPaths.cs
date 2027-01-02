using Clipper2Lib;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Cutting.Export;

/// <summary>Where the middle of the bit goes for one piece, and what the bit cannot reach.</summary>
internal sealed class ToolPaths
{
    // Points closer to the line than this are left out; old controllers stutter on very short moves.
    private const double Smoothing = 0.004;

    // Offsetting leaves slivers along curves thinner than twice this, which are not real leftovers.
    private const double SliverMm = 0.04;

    private readonly Dictionary<int, IReadOnlyList<PathD>> loops = [];

    public ToolPaths(CutPart part, double toolDiameter)
    {
        var radius = toolDiameter / 2;
        for (var i = 0; i < part.Shape.Paths.Count; i++)
        {
            var path = part.Shape.Paths[i];
            if (Clipper.Area(path) < 0)
                AddHole(i, path, radius);
            else
                AddOuter(i, path, radius);
        }
    }

    /// <summary>Holes the bit does not fit in; they are not cut.</summary>
    public int HolesTooSmall { get; private set; }

    /// <summary>Inside corners that come out round.</summary>
    public int RoundedCorners { get; private set; }

    /// <summary>Slots narrower than the bit that stay closed.</summary>
    public int ClosedSlots { get; private set; }

    /// <summary>The closed paths that cut one boundary of the piece, in order.</summary>
    public IReadOnlyList<PathD> For(int ring) => loops[ring];

    private void AddHole(int ring, PathD path, double radius)
    {
        var hole = Region.From([new PathD(Enumerable.Reverse(path))]);
        var inner = hole.Offset(-radius);
        if (inner.IsEmpty)
            HolesTooSmall++;
        else
            CountLeftovers(hole.Subtract(inner.Offset(radius)), radius);
        // Cut as the wall of a hole, so the material is on the outside of the path.
        loops[ring] = Smooth(inner.Paths.Select(loop => new PathD(Enumerable.Reverse(loop))));
    }

    private void AddOuter(int ring, PathD path, double radius)
    {
        var solid = Region.From([path]);
        var around = solid.Offset(radius);
        // A mouth narrower than the bit closes and leaves a pocket, which is cut before the outside.
        ClosedSlots += around.Paths.Count(loop => Clipper.Area(loop) < 0);
        CountLeftovers(around.Offset(-radius).Subtract(solid), radius);
        loops[ring] = Smooth(around.Paths.OrderBy(Clipper.Area));
    }

    private void CountLeftovers(Region left, double radius)
    {
        foreach (var piece in left.Offset(-SliverMm).Pieces())
        {
            if (piece.Area > radius * radius)
                ClosedSlots++;
            else
                RoundedCorners++;
        }
    }

    private static List<PathD> Smooth(IEnumerable<PathD> paths) =>
        paths.Select(path => NestOutline.Reduce(path, Smoothing)).Where(path => path.Count > 2).ToList();
}
