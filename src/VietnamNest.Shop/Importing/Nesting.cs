using Clipper2Lib;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Importing;

/// <summary>Sorts outlines into pieces: the outermost is material, the next one in is a hole, and so on.</summary>
internal static class Nesting
{
    public static List<ImportedPiece> Pieces(IReadOnlyList<Loop> loops, IReadOnlyList<string> groups,
        CancellationToken cancel)
    {
        // A holder is always larger than what it holds, so it comes first.
        var order = loops.OrderByDescending(loop => loop.Area).ToList();
        var parent = new int[order.Count];
        var depth = new int[order.Count];
        var holes = new List<int>[order.Count];
        for (var i = 0; i < order.Count; i++)
        {
            cancel.ThrowIfCancellationRequested();
            parent[i] = Holder(order, i);
            depth[i] = parent[i] < 0 ? 0 : depth[parent[i]] + 1;
            if (depth[i] % 2 == 0)
                holes[i] = [];
            else
                holes[parent[i]].Add(i);
        }

        var pieces = new List<ImportedPiece>();
        for (var i = 0; i < order.Count; i++)
        {
            if (depth[i] % 2 != 0)
                continue;
            var shape = Region.From([order[i].Points]);
            if (holes[i].Count > 0)
                shape = shape.Subtract(Region.From(new PathsD(holes[i].Select(Turned))));
            if (!shape.IsEmpty)
                pieces.Add(new ImportedPiece(shape, [], groups[order[i].Group]));
        }
        return pieces;

        // All the same way round, so that holes that overlap do not cancel out.
        PathD Turned(int i) => Clipper.Area(order[i].Points) >= 0
            ? order[i].Points
            : new PathD(Enumerable.Reverse(order[i].Points));
    }

    // The smallest outline that holds this one: the last of the larger ones that does.
    private static int Holder(List<Loop> order, int index)
    {
        var inner = order[index];
        for (var i = index - 1; i >= 0; i--)
        {
            var outer = order[i];
            if (outer.Bounds.left <= inner.Bounds.left + 1e-6 && outer.Bounds.right >= inner.Bounds.right - 1e-6
                && outer.Bounds.top <= inner.Bounds.top + 1e-6 && outer.Bounds.bottom >= inner.Bounds.bottom - 1e-6
                && IsInside(inner.Points, outer.Points))
                return i;
        }
        return -1;
    }

    /// <summary>Judged by the first point of the inner outline that is not on the edge of the outer one.</summary>
    private static bool IsInside(PathD inner, PathD outer)
    {
        for (var i = 0; i < inner.Count; i++)
        {
            foreach (var point in new[] { inner[i], Geo.Middle(inner[i], inner[(i + 1) % inner.Count]) })
            {
                var at = Clipper.PointInPolygon(point, outer, Region.Precision);
                if (at != PointInPolygonResult.IsOn)
                    return at == PointInPolygonResult.IsInside;
            }
        }
        return false;
    }
}
