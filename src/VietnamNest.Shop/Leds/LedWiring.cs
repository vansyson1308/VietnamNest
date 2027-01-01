using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Leds;

/// <summary>Puts modules in the order a worker wires them and splits them into runs.</summary>
internal static class LedWiring
{
    public static (IReadOnlyList<LedPosition> Positions, int Runs) Order(
        IReadOnlyList<LitArea> areas, int mostPerRun, double longestJump)
    {
        var most = Math.Max(1, mostPerRun);
        var ordered = new List<LedPosition>();
        var (run, inRun) = (0, 0);
        foreach (var area in areas.Where(area => area.Placement.Modules.Count > 0))
        {
            foreach (var next in Chain(area, ordered.Count == 0 ? null : ordered[^1]))
            {
                var tooFar = ordered.Count > 0 && Distance(ordered[^1], next) > longestJump;
                if (ordered.Count == 0 || inRun == most || tooFar)
                    (run, inRun) = (run + 1, 0);
                ordered.Add(next with { Run = run });
                inRun++;
            }
        }
        return (ordered, run);
    }

    // From one module to the nearest one left, starting next to where the last letter ended.
    private static IEnumerable<LedPosition> Chain(LitArea area, LedPosition? last)
    {
        var left = area.Placement.Modules
            .Select(box => new LedPosition(box.X + area.X, box.Y + area.Y, box.Radians, area.Glyph)).ToList();
        var at = last ?? new LedPosition(area.Shape.MinX + area.X, area.Shape.MinY + area.Y, 0, area.Glyph);
        while (left.Count > 0)
        {
            at = left.MinBy(position => Distance(at, position))!;
            left.Remove(at);
            yield return at;
        }
    }

    private static double Distance(LedPosition a, LedPosition b) =>
        Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}
