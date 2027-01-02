using VietnamNest.Shop.Leds;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs.Strokes;

namespace VietnamNest.Shop.Signs;

/// <summary>
/// LED modules in the box behind a cut-out panel: straight rows on a square grid, as a worker lays them, left
/// out where no letter is in front.
/// </summary>
internal static class BoxLeds
{
    // Letters are looked at this many times across one pitch.
    private const int LooksPerPitch = 8;

    // A letter that only brushes a square of the grid is lit from the next one.
    private const double LeastLitMm2 = 1;

    public static LedLayout Plan(SignContext context)
    {
        var glyphs = context.Artwork.Glyphs;
        var rows = RowsBehind(context.Artwork.Outline, context)
            .Select(modules => new LitArea(0, context.Artwork.Outline, new ModulePlacement(modules, [], false), 0, 0));
        var layout = LedPlanner.Assemble(rows.ToList(), context.Module!, context.PitchMm, context.Prices.PowerSupplies,
            context.Spec.PowerSupplyId, context.Rules).Layout;
        return layout with
        {
            Positions = layout.Positions.Select(at => at with { Glyph = NearestGlyph(glyphs, at) }).ToList(),
        };
    }

    /// <summary>A module in the middle of every cell of the grid that has some letter in it, row by row from below.</summary>
    private static IEnumerable<List<OrientedBox>> RowsBehind(Region outline, SignContext context)
    {
        var (pitch, module) = (context.PitchMm, context.Module!);
        var panel = BackgroundPanel.SizeOf(context.Spec, context.Artwork);
        var frame = BackgroundPanel.Around(context.Artwork, panel.WidthMm, panel.HeightMm);
        var columns = Centers(outline.MinX, outline.MaxX, frame.MinX, frame.MaxX, pitch, module.LengthMm,
            context.Rules);
        var rows = Centers(outline.MinY, outline.MaxY, frame.MinY, frame.MaxY, pitch, module.WidthMm, context.Rules);
        foreach (var row in Cells(rows, outline.MinY, outline.MaxY))
        {
            var band = outline.Intersect(Region.Rectangle(outline.MinX, row.From, outline.Width, row.To - row.From));
            var modules = Cells(columns, outline.MinX, outline.MaxX)
                .Where(cell => band.Intersect(Region.Rectangle(cell.From, row.From, cell.To - cell.From,
                    row.To - row.From)).Area > LeastLitMm2)
                .Select(cell => new OrientedBox(cell.Center, row.Center, 0, module.LengthMm, module.WidthMm))
                .ToList();
            if (modules.Count > 0)
                yield return modules;
        }
    }

    /// <summary>
    /// Evenly spread over the letters, a pitch apart or a little less, and drawn in where the end ones would
    /// run into the side of the box.
    /// </summary>
    private static List<double> Centers(double from, double to, double boxFrom, double boxTo, double pitch,
        double size, LedRules rules)
    {
        var count = (int)Math.Ceiling((to - from) / pitch);
        var room = size / 2 + rules.EdgeClearanceMm;
        var start = (from + to - (count - 1) * pitch) / 2;
        var first = Math.Max(start, Math.Min(boxFrom + room, (from + to) / 2));
        var last = Math.Min(from + to - start, Math.Max(boxTo - room, (from + to) / 2));
        while (count > 1 && (last - first) / (count - 1) < size + rules.GapMm)
            count--;
        return count == 1
            ? [(first + last) / 2]
            : Enumerable.Range(0, count).Select(i => first + i * (last - first) / (count - 1)).ToList();
    }

    /// <summary>The stretch each center is nearest to, the end ones as far as the letters go.</summary>
    private static IEnumerable<(double Center, double From, double To)> Cells(List<double> centers, double from,
        double to) => centers.Select((center, i) => (center, i == 0 ? from : (centers[i - 1] + center) / 2,
            i == centers.Count - 1 ? to : (center + centers[i + 1]) / 2));

    /// <summary>Letters with a spot further from every module than light spreads evenly.</summary>
    public static IReadOnlyList<int> DarkLetters(SignContext context, LedLayout layout)
    {
        var (step, reach) = (layout.PitchMm / LooksPerPitch, ModuleFit.FurthestShare * layout.PitchMm);
        var modules = new NearbyGrid(layout.PitchMm);
        foreach (var (at, i) in layout.Positions.Select((at, i) => (at, i)))
            modules.Add(i, at.X, at.Y);
        return Enumerable.Range(0, context.Artwork.Glyphs.Count).AsParallel().AsOrdered()
            .Where(glyph => SpotsOn(context.Artwork.Glyphs[glyph].Shape, step).Any(IsDark))
            .ToList();

        bool IsDark((double X, double Y) spot) => !modules.Around(spot.X, spot.Y, reach)
            .Select(i => layout.Positions[i])
            .Any(at => Square(at.X - spot.X) + Square(at.Y - spot.Y) <= reach * reach);
    }

    private static IEnumerable<(double X, double Y)> SpotsOn(Region shape, double step)
    {
        for (var y = shape.MinY + step / 2; y < shape.MaxY; y += step)
        {
            for (var x = shape.MinX + step / 2; x < shape.MaxX; x += step)
            {
                if (shape.Contains(x, y))
                    yield return (x, y);
            }
        }
    }

    private static double Square(double value) => value * value;

    private static int NearestGlyph(IReadOnlyList<SignGlyph> glyphs, LedPosition at) =>
        Enumerable.Range(0, glyphs.Count).MinBy(i =>
        {
            var shape = glyphs[i].Shape;
            var dx = Math.Max(0, Math.Max(shape.MinX - at.X, at.X - shape.MaxX));
            var dy = Math.Max(0, Math.Max(shape.MinY - at.Y, at.Y - shape.MaxY));
            return dx * dx + dy * dy;
        });
}
