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

    /// <summary>A module in the middle of every square that has some letter in it, row by row from below.</summary>
    private static IEnumerable<List<OrientedBox>> RowsBehind(Region outline, SignContext context)
    {
        var (pitch, module) = (context.PitchMm, context.Module!);
        var columns = (int)Math.Ceiling(outline.Width / pitch);
        var rows = (int)Math.Ceiling(outline.Height / pitch);
        var left = (outline.MinX + outline.MaxX - columns * pitch) / 2;
        var bottom = (outline.MinY + outline.MaxY - rows * pitch) / 2;
        for (var row = 0; row < rows; row++)
        {
            var band = outline.Intersect(Region.Rectangle(left, bottom + row * pitch, columns * pitch, pitch));
            var modules = Enumerable.Range(0, columns)
                .Select(column => Region.Rectangle(left + column * pitch, bottom + row * pitch, pitch, pitch))
                .Where(square => band.Intersect(square).Area > LeastLitMm2)
                .Select(square => new OrientedBox(square.MinX + pitch / 2, square.MinY + pitch / 2, 0,
                    module.LengthMm, module.WidthMm))
                .ToList();
            if (modules.Count > 0)
                yield return modules;
        }
    }

    private static int NearestGlyph(IReadOnlyList<SignGlyph> glyphs, LedPosition at) =>
        Enumerable.Range(0, glyphs.Count).MinBy(i =>
        {
            var shape = glyphs[i].Shape;
            var dx = Math.Max(0, Math.Max(shape.MinX - at.X, at.X - shape.MaxX));
            var dy = Math.Max(0, Math.Max(shape.MinY - at.Y, at.Y - shape.MaxY));
            return dx * dx + dy * dy;
        });
}
