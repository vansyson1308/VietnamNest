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

    // Acrylic kept around a letter before the letters next to it may have any.
    public const double SeamRoom = 5;
    private const double SeamStep = 1;

    /// <summary>Letters with sheets of their own have to stand this far apart for both to get that room.</summary>
    public const double SeamedLettersApartMm = 2 * SeamRoom + PlayMm;

    /// <summary>The acrylic each of two letters gets to be glued by, when a seam runs between them.</summary>
    public static double GluedRimMm(double apart) => Math.Max(0, (apart - PlayMm) / 2);

    private sealed record Counter(Region Shape, string Text);

    public static IEnumerable<CutPart> Cut(SignContext context, List<Notice> notices)
    {
        var artwork = context.Artwork;
        var spec = BackgroundPanel.SizeOf(context.Spec, artwork);
        var frame = BackgroundPanel.Around(artwork, spec.WidthMm, spec.HeightMm);
        BackgroundPanel.ReportSize(frame, artwork, notices);
        var pieces = frame.Subtract(artwork.Outline.Offset(OffsetOf(context, LayerRole.Panel))).Pieces();
        var sheet = Region.UnionAll(pieces.Where(piece => ReachesEdge(piece, frame)));
        var counters = pieces.Where(piece => !ReachesEdge(piece, frame) && BackgroundPanel.IsWorthCutting(piece))
            .Select(piece => new Counter(piece, LetterAround(artwork, piece))).ToList();
        if (counters.Count > 0)
        {
            notices.Add(new Notice(NoticeLevel.Info,
                $"Có {counters.Count} lòng chữ rơi rời khỏi tấm nền. Giữ lại, dán lên mica theo đường khắc."));
        }
        return BackgroundPanel.Divide(frame, sheet, spec.MaterialId, context, notices)
            .Concat(CounterParts(counters, spec.MaterialId, context))
            .Concat(context.Construction.Layers.Where(layer => layer.Role == LayerRole.Diffuser)
                .SelectMany(layer => Diffusers(layer, frame, counters, context, notices)));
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
            Color = context.ColorOf(LayerRole.Panel, materialId),
            MayTurn = context.Prices.Material(materialId)?.PartsMayTurn ?? true,
        });
    }

    private static IEnumerable<CutPart> Diffusers(SignLayer layer, Region frame, List<Counter> counters,
        SignContext context, List<Notice> notices)
    {
        var inside = frame.Offset(-PlayMm, CornerStyle.Sharp);
        var taken = Region.Empty;
        var (number, isJointed) = (0, false);
        var clusters = Clusters(layer, context).ToList();
        for (var i = 0; i < clusters.Count; i++)
        {
            var cluster = clusters[i];
            var letters = FilledLetters(cluster);
            var others = FilledLetters(clusters.Skip(i + 1).SelectMany(later => later));
            // Nobody sees this edge, so its corners stay square: quicker to cut and to lay out. Shrinking with
            // sharp corners as well would drive spikes from narrow inside corners into the letters.
            var joined = letters.Offset(layer.OffsetMm + JoinGap / 2, CornerStyle.Sharp).Offset(-JoinGap / 2);
            var shape = Filled(joined).Intersect(inside).Subtract(taken.Offset(PlayMm))
                .Subtract(NearerTo(others, letters));
            taken = taken.Union(shape);
            var whole = shape.Pieces();
            var pieces = whole.SelectMany(piece => SheetJoints.Split(piece, layer.MaterialId, context.Prices)).ToList();
            isJointed |= pieces.Count > whole.Count;
            foreach (var piece in pieces)
            {
                // Lines that reach into each other leave scraps with no letter in front.
                var behind = LettersBefore(piece, cluster);
                if (behind.Count == 0)
                    continue;
                yield return new CutPart
                {
                    Id = $"K{++number}",
                    Name = $"Mica độn {PartNames.Letters(behind)}",
                    Shape = piece.Move(-piece.MinX, -piece.MinY),
                    Marks = CounterMarks(piece, counters),
                    MaterialId = layer.MaterialId,
                    Color = context.ColorOf(layer.Role, layer.MaterialId),
                    MayTurn = context.Prices.Material(layer.MaterialId)?.PartsMayTurn ?? true,
                };
            }
        }
        if (isJointed)
        {
            notices.Add(new Notice(NoticeLevel.Warning, "Mica độn lớn hơn khổ tấm đang có, phải chắp mảnh sau tấm "
                + "nền. Muốn liền một tấm thì thêm khổ lớn hơn vào Bảng giá."));
        }
    }

    // Neighbors on a line share one piece as long as it still fits a sheet.
    private static IEnumerable<List<SignGlyph>> Clusters(SignLayer layer, SignContext context)
    {
        var longest = PanelSeams.LargestSheet(layer.MaterialId, context.Prices).Long - 2 * SheetRoom.MarginMm;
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

    /// <summary>
    /// Where the other letters are nearer than these, as far as <see cref="SeamRoom"/>: two sheets meet halfway
    /// between the letters. The sheet that comes later stays <see cref="PlayMm"/> away, so that room is theirs.
    /// </summary>
    private static Region NearerTo(Region others, Region letters)
    {
        var near = others.Offset(PlayMm).Subtract(letters);
        for (var distance = PlayMm; distance <= SeamRoom; distance += SeamStep)
            near = near.Union(others.Offset(distance).Subtract(letters.Offset(distance)));
        return near;
    }

    private static List<string> LettersBefore(Region piece, List<SignGlyph> cluster)
    {
        var useful = piece.Offset(-PlayMm);
        return cluster.Where(glyph => !Filled(glyph.Shape).Intersect(useful).IsEmpty).Select(glyph => glyph.Text)
            .ToList();
    }

    private static Region FilledLetters(IEnumerable<SignGlyph> glyphs) =>
        Region.UnionAll(glyphs.Select(glyph => Filled(glyph.Shape)));

    private static Region Filled(Region shape) =>
        Region.From(new PathsD(shape.Paths.Where(path => Clipper.Area(path) > 0)));

    private static List<MarkPath> CounterMarks(Region piece, List<Counter> counters) => counters
        .SelectMany(counter => counter.Shape.Offset(-HiddenBy).Paths)
        .SelectMany(path => path.Exists(point => !piece.Contains(point.x, point.y))
            ? SheetJoints.OnPiece(new MarkPath([.. path, path[0]], false), piece)
            : [new MarkPath(path, true)])
        .Select(mark => mark with
        {
            Points = new PathD(mark.Points.Select(point => new PointD(point.x - piece.MinX, point.y - piece.MinY))),
        })
        .ToList();
}
