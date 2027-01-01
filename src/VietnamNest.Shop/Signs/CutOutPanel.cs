using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs;

/// <summary>
/// Letters cut out of a panel, with acrylic behind them. The counters of letters such as A and O fall out
/// of the panel, so they become parts of their own and their place is engraved on the acrylic.
/// </summary>
internal static class CutOutPanel
{
    // Letters whose acrylic comes this close share one sheet of it.
    private const double JoinGap = 40;

    // Between two sheets of acrylic that meet, and between acrylic and the edge of the panel.
    private const double PlayMm = 1;

    // The engraved line sits just under the counter's edge, where nobody sees it.
    private const double HiddenBy = 0.5;
    private const double SheetMargin = 10;

    private sealed record Counter(Region Shape, string Text);

    public static IEnumerable<CutPart> Cut(SignContext context, List<Notice> notices)
    {
        var artwork = context.Artwork;
        var spec = PanelOf(context);
        var frame = BackgroundPanel.Around(artwork, spec.WidthMm, spec.HeightMm);
        BackgroundPanel.ReportSize(frame, artwork, notices);
        var pieces = frame.Subtract(artwork.Outline.Offset(OffsetOf(context, LayerRole.Panel))).Pieces();
        var sheet = Region.UnionAll(pieces.Where(piece => ReachesEdge(piece, frame)));
        var counters = pieces.Where(piece => !ReachesEdge(piece, frame))
            .Select(piece => new Counter(piece, LetterAround(artwork, piece))).ToList();
        if (counters.Count > 0)
        {
            notices.Add(new Notice(NoticeLevel.Info,
                $"Có {counters.Count} lòng chữ rơi rời khỏi tấm nền. Giữ lại, dán lên mica theo đường khắc."));
        }
        return BackgroundPanel.Divide(frame, sheet, spec.MaterialId, context, notices)
            .Concat(CounterParts(counters, spec.MaterialId, context))
            .Concat(context.Construction.Layers.Where(layer => layer.Role == LayerRole.Diffuser)
                .SelectMany(layer => Diffusers(layer, frame, counters, context)));
    }

    private static PanelSpec PanelOf(SignContext context)
    {
        var layer = context.Construction.Layers.FirstOrDefault(layer => layer.Role == LayerRole.Panel);
        return context.Spec.Panel
            ?? BackgroundPanel.UsualFor(context.Artwork, context.TallestLetterMm, layer?.MaterialId ?? "alu-3");
    }

    private static double OffsetOf(SignContext context, LayerRole role) =>
        context.Construction.Layers.FirstOrDefault(layer => layer.Role == role)?.OffsetMm ?? 0;

    private static bool ReachesEdge(Region piece, Region frame) =>
        piece.MinX < frame.MinX + 0.01 || piece.MinY < frame.MinY + 0.01
        || piece.MaxX > frame.MaxX - 0.01 || piece.MaxY > frame.MaxY - 0.01;

    // The smallest letter whose bounds hold the counter.
    private static string LetterAround(SignArtwork artwork, Region counter) => artwork.Glyphs
        .Where(glyph => glyph.Shape.MinX <= counter.MinX && glyph.Shape.MaxX >= counter.MaxX
            && glyph.Shape.MinY <= counter.MinY && glyph.Shape.MaxY >= counter.MaxY)
        .MinBy(glyph => glyph.Shape.Width * glyph.Shape.Height)?.Text ?? "";

    private static IEnumerable<CutPart> CounterParts(List<Counter> counters, string materialId, SignContext context)
    {
        var groups = new List<(Region Shape, List<string> Letters)>();
        foreach (var counter in counters)
        {
            var shape = counter.Shape.Move(-counter.Shape.MinX, -counter.Shape.MinY);
            var same = groups.Find(group => PieceGroup.AreSame(group.Shape, shape));
            if (same.Letters is null)
                groups.Add((shape, [counter.Text]));
            else
                same.Letters.Add(counter.Text);
        }
        return groups.Select((group, i) => new CutPart
        {
            Id = $"N-R{i + 1}",
            Name = $"Lòng {PartNames.Letters(group.Letters)}",
            Shape = group.Shape,
            Quantity = group.Letters.Count,
            MaterialId = materialId,
            MayTurn = context.Prices.Material(materialId)?.PartsMayTurn ?? true,
        });
    }

    private static IEnumerable<CutPart> Diffusers(SignLayer layer, Region frame, List<Counter> counters,
        SignContext context)
    {
        var inside = frame.Offset(-PlayMm, CornerStyle.Sharp);
        var taken = Region.Empty;
        var number = 0;
        foreach (var cluster in Clusters(layer, context))
        {
            var letters = Region.UnionAll(cluster.Select(glyph => Filled(glyph.Shape)));
            var joined = letters.Offset(layer.OffsetMm + JoinGap / 2).Offset(-JoinGap / 2);
            var shape = Filled(joined).Intersect(inside).Subtract(taken.Offset(PlayMm));
            taken = taken.Union(shape);
            foreach (var piece in shape.Pieces())
            {
                var behind = cluster.Where(glyph => !glyph.Shape.Intersect(piece).IsEmpty).Select(glyph => glyph.Text);
                yield return new CutPart
                {
                    Id = $"K{++number}",
                    Name = $"Mica độn {PartNames.Letters(behind)}",
                    Shape = piece.Move(-piece.MinX, -piece.MinY),
                    Marks = CounterMarks(piece, counters),
                    MaterialId = layer.MaterialId,
                    MayTurn = context.Prices.Material(layer.MaterialId)?.PartsMayTurn ?? true,
                };
            }
        }
    }

    // Neighbors on a line share one piece as long as it still fits a sheet.
    private static IEnumerable<List<SignGlyph>> Clusters(SignLayer layer, SignContext context)
    {
        var longest = PanelSeams.LargestSheet(layer.MaterialId, context.Prices).Long - 2 * SheetMargin;
        var cluster = new List<SignGlyph>();
        var (left, right) = (0.0, 0.0);
        foreach (var glyph in context.Artwork.Glyphs.OrderBy(glyph => glyph.Line).ThenBy(glyph => glyph.Shape.MinX))
        {
            var joins = cluster.Count > 0 && cluster[0].Line == glyph.Line
                && glyph.Shape.MinX - right <= 2 * layer.OffsetMm + JoinGap
                && Math.Max(right, glyph.Shape.MaxX) - left + 2 * layer.OffsetMm <= longest;
            if (!joins && cluster.Count > 0)
            {
                yield return cluster;
                cluster = [];
            }
            if (cluster.Count == 0)
                (left, right) = (glyph.Shape.MinX, glyph.Shape.MaxX);
            cluster.Add(glyph);
            right = Math.Max(right, glyph.Shape.MaxX);
        }
        if (cluster.Count > 0)
            yield return cluster;
    }

    private static Region Filled(Region shape) =>
        Region.From(new PathsD(shape.Paths.Where(path => Clipper.Area(path) > 0)));

    private static List<MarkPath> CounterMarks(Region piece, List<Counter> counters) => counters
        .Where(counter => piece.Contains((counter.Shape.MinX + counter.Shape.MaxX) / 2,
            (counter.Shape.MinY + counter.Shape.MaxY) / 2))
        .SelectMany(counter => counter.Shape.Offset(-HiddenBy).Move(-piece.MinX, -piece.MinY).Paths)
        .Select(path => new MarkPath(path, true))
        .ToList();
}
