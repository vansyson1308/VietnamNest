using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs;

/// <summary>Cuts the flat layers of raised and flat letters: face, rim, back and core.</summary>
internal sealed class LayerCutter(SignContext context, SignBuildOptions options, IReadOnlyList<PieceReading> readings)
{
    private const double QuarterTurn = Math.PI / 2;

    /// <summary>Brushed sheets that run up the letters; the parts lie on their side.</summary>
    private readonly HashSet<string> upright = context.Construction.Layers.Select(layer => layer.MaterialId).Distinct()
        .Where(id => SheetJoints.RunsUpright(readings.Select(reading => reading.Group.Shape).ToList(), id,
            context.Prices)).ToHashSet();

    private readonly HashSet<string> codes = [];
    private readonly List<Loss> losses = [];
    private readonly List<(PieceReading Reading, SignLayer Layer)> jointed = [];

    /// <summary>A layer that did not stay whole when it was drawn in.</summary>
    private sealed record Loss(PieceReading Reading, SignLayer Layer, int PieceCount);

    public IEnumerable<CutPart> Cut(PieceReading reading) =>
        context.Construction.Layers.SelectMany(layer => Cut(reading, layer));

    /// <summary>
    /// What broke up, vanished or had to be jointed in everything cut so far, one sentence for each layer.
    /// </summary>
    public IEnumerable<Notice> Losses()
    {
        var notices = losses
            .GroupBy(loss => (loss.Layer, IsGone: loss.PieceCount == 0, loss.Reading.Group.First.IsBody))
            .Select(same => Report([.. same]));
        return [.. notices, .. ReportJoints(), .. ReportGrain()];
    }

    private IEnumerable<Notice> ReportGrain() => upright.Select(id => new Notice(NoticeLevel.Info,
        $"{context.Prices.Material(id)!.Name}: chữ cao hơn bề ngang tấm nên vân chạy dọc theo chiều cao chữ, "
        + "giống nhau ở mọi chữ."));

    private IEnumerable<Notice> ReportJoints()
    {
        if (jointed.Count == 0)
            return [];
        var layers = jointed.Select(item => PartNames.OfLayer(item.Layer.Role)).Distinct().ToList();
        var layer = string.Join(", ", layers.Skip(1).Select(LowerFirst).Prepend(layers[0]));
        var large = jointed.Select(item => item.Reading).Distinct().ToList();
        return [SignNotices.About(context, large, NoticeLevel.Warning,
            $"{layer} của {LowerFirst(PartNames.OfPieces(large.Select(reading => reading.Group)))} lớn hơn khổ tấm "
            + "đang có, phải chắp mảnh khi ráp. Muốn liền một tấm thì thêm khổ lớn hơn vào Bảng giá.")];
    }

    private Notice Report(List<Loss> same)
    {
        var (first, layer, pieceCount) = same[0];
        var inset = PartNames.Mm(-layer.OffsetMm);
        var height = context.TallEnough(same.Select(loss =>
            (loss.Reading.Group, HeightToStayWhole(loss.Reading.Group, -layer.OffsetMm))));
        var part = $"{PartNames.OfLayer(layer.Role)} của "
            + LowerFirst(PartNames.OfPieces(same.Select(loss => loss.Reading.Group)));
        var pieces = same.Count == 1 ? $"{pieceCount} mảnh" : "nhiều mảnh";
        var text = pieceCount == 0
            ? $"{part} mất hẳn khi thu vào {inset} mm vì nét quá mảnh. {PartNames.Capitalize(height)}."
            : $"{part} vỡ thành {pieces} khi thu vào {inset} mm vì có chỗ nét quá hẹp. "
                + $"Dán ghép lại khi ráp, hoặc {height}.";
        var level = pieceCount == 0 && first.Group.First.IsBody ? NoticeLevel.Problem : NoticeLevel.Warning;
        return SignNotices.About(context, same.Select(loss => loss.Reading), level, text);
    }

    private List<CutPart> Cut(PieceReading reading, SignLayer layer)
    {
        var group = reading.Group;
        var liesTurned = upright.Contains(layer.MaterialId);
        var outline = Outline(reading, layer);
        var whole = (liesTurned ? outline.Rotate(QuarterTurn) : outline).Pieces();
        if (layer.OffsetMm < 0 && whole.Count != 1 && layer.Role != LayerRole.Rim)
            losses.Add(new Loss(reading, layer, whole.Count));
        var pieces = whole.SelectMany(piece => SheetJoints.Split(piece, layer.MaterialId, context.Prices)).ToList();
        var isJointed = pieces.Count > whole.Count;
        if (isJointed)
            jointed.Add((reading, layer));
        var code = UniqueCode($"{group.Code}-{PartNames.CodeOf(layer.Role)}");
        var marks = MarksFor(reading, layer, code);
        if (liesTurned)
            marks = marks.ConvertAll(TurnQuarter);
        return pieces.Select((piece, i) =>
        {
            var suffix = pieces.Count == 1 ? "" : $"{i + 1}";
            return new CutPart
            {
                Id = code + suffix,
                Name = NameOf(group, layer.Role, pieces, i, isJointed),
                Shape = piece.Move(-piece.MinX, -piece.MinY),
                Marks = OnPiece(marks, piece),
                Quantity = group.Uses.Count,
                MaterialId = layer.MaterialId,
                Color = context.ColorOf(layer.Role, layer.MaterialId),
                MayTurn = context.Prices.Material(layer.MaterialId)?.PartsMayTurn ?? true,
            };
        }).ToList();
    }

    private static Region Outline(PieceReading reading, SignLayer layer)
    {
        var outline = reading.Group.Shape.Offset(layer.OffsetMm);
        if (layer.Role == LayerRole.Rim && layer.RimWidthMm > 0)
            outline = outline.Subtract(outline.Offset(-layer.RimWidthMm));
        return layer.Mirrored ? outline.Mirror() : outline;
    }

    // A rim falls apart into one ring per boundary; anything else should have stayed whole.
    private static string NameOf(PieceGroup group, LayerRole role, IReadOnlyList<Region> pieces, int index,
        bool isJointed)
    {
        var layer = PartNames.OfLayer(role);
        if (pieces.Count == 1)
            return PartNames.OfPart(layer, group);
        if (role != LayerRole.Rim || isJointed)
            return PartNames.OfPart(layer, group, $"phần {index + 1}/{pieces.Count}");
        var isOuter = pieces[index] == pieces.MaxBy(piece => piece.Width);
        return PartNames.OfPart(layer, group, isOuter ? "vòng ngoài" : "vòng trong");
    }

    private string UniqueCode(string code)
    {
        var unique = code;
        for (var i = 2; !codes.Add(unique); i++)
            unique = $"{code}-{i}";
        return unique;
    }

    private List<MarkPath> MarksFor(PieceReading reading, SignLayer layer, string code)
    {
        var modules = reading.Modules?.Modules ?? [];
        var marks = new List<MarkPath>();
        if (layer.Role == LayerRole.Back && context.Module is { } size)
        {
            marks.AddRange(modules.SelectMany(module => PartMarks.OfModule(module, size, options.MarkModuleOutlines))
                .Select(mark => layer.Mirrored ? Mirror(mark) : mark));
        }
        var inset = Math.Max(0, -layer.OffsetMm);
        if (IsHidden(layer) && PartMarks.FindCodeSpot(reading.Map, code, inset, modules) is { } spot)
        {
            var (x, radians) = layer.Mirrored ? (-spot.X, PartMarks.Readable(-spot.Radians)) : (spot.X, spot.Radians);
            marks.AddRange(EngravedText.Draw(code, x, spot.Y, spot.Height, radians));
        }
        return marks;
    }

    // A code on a lit face would show as a shadow, and one on a front that is cut face up would be seen.
    private bool IsHidden(SignLayer layer) => layer.Role switch
    {
        LayerRole.Back or LayerRole.Core => true,
        LayerRole.Face => layer.Mirrored && context.Construction.Lighting != Lighting.Front,
        _ => false,
    };

    private static MarkPath TurnQuarter(MarkPath mark) =>
        mark with { Points = new PathD(mark.Points.Select(point => new PointD(-point.y, point.x))) };

    private static MarkPath Mirror(MarkPath mark) =>
        mark with { Points = new PathD(mark.Points.Select(point => new PointD(-point.x, point.y))) };

    private static List<MarkPath> OnPiece(List<MarkPath> marks, Region piece) => marks
        .SelectMany(mark => SheetJoints.OnPiece(mark, piece))
        .Select(mark => mark with
        {
            Points = new PathD(mark.Points.Select(point => new PointD(point.x - piece.MinX, point.y - piece.MinY))),
        })
        .ToList();

    private static double HeightToStayWhole(PieceGroup group, double inset)
    {
        var height = Math.Ceiling(group.HeightMm / 10) * 10;
        while (height < 20 * group.HeightMm && group.Shape.Offset(-inset * group.HeightMm / height).Pieces().Count != 1)
            height += 10;
        return height;
    }

    private static string LowerFirst(string text) => char.ToLowerInvariant(text[0]) + text[1..];
}
