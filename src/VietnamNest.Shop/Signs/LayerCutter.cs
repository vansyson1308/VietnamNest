using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs;

/// <summary>Cuts the flat layers of raised and flat letters: face, rim, back and core.</summary>
internal sealed class LayerCutter(SignContext context, SignBuildOptions options)
{
    private readonly HashSet<string> codes = [];
    private readonly List<Loss> losses = [];

    /// <summary>A layer that did not stay whole when it was drawn in.</summary>
    private sealed record Loss(PieceReading Reading, SignLayer Layer, int PieceCount);

    public IEnumerable<CutPart> Cut(PieceReading reading) =>
        context.Construction.Layers.SelectMany(layer => Cut(reading, layer));

    /// <summary>What broke up or vanished in everything cut so far, one sentence for each layer.</summary>
    public IEnumerable<Notice> Losses() => losses
        .GroupBy(loss => (loss.Layer, IsGone: loss.PieceCount == 0, loss.Reading.Group.First.IsBody))
        .Select(same => Report([.. same]));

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
        return SignNotices.About(same.Select(loss => loss.Reading), level, text);
    }

    private List<CutPart> Cut(PieceReading reading, SignLayer layer)
    {
        var group = reading.Group;
        var pieces = Outline(reading, layer).Pieces();
        if (layer.OffsetMm < 0 && pieces.Count != 1 && layer.Role != LayerRole.Rim)
            losses.Add(new Loss(reading, layer, pieces.Count));
        var code = UniqueCode($"{group.Code}-{PartNames.CodeOf(layer.Role)}");
        var marks = MarksFor(reading, layer, code);
        return pieces.Select((piece, i) =>
        {
            var suffix = pieces.Count == 1 ? "" : $"{i + 1}";
            return new CutPart
            {
                Id = code + suffix,
                Name = NameOf(group, layer.Role, pieces, i),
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
    private static string NameOf(PieceGroup group, LayerRole role, IReadOnlyList<Region> pieces, int index)
    {
        var layer = PartNames.OfLayer(role);
        if (pieces.Count == 1)
            return PartNames.OfPart(layer, group);
        if (role != LayerRole.Rim)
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

    private static MarkPath Mirror(MarkPath mark) =>
        mark with { Points = new PathD(mark.Points.Select(point => new PointD(-point.x, point.y))) };

    private static List<MarkPath> OnPiece(List<MarkPath> marks, Region piece) => marks
        .Where(mark => mark.Points.All(point => piece.Contains(point.x, point.y)))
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
