using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs;

/// <summary>A plain panel the letters are fixed to.</summary>
internal static class BackgroundPanel
{
    private const double RoundTo = 10;

    private const double ThinnestPieceMm = 2;

    /// <summary>The panel in sign coordinates, with the lettering in its middle.</summary>
    public static Region Around(SignArtwork artwork, double width, double height)
    {
        var left = artwork.Glyphs.Min(glyph => glyph.Shape.MinX) - (width - artwork.WidthMm) / 2;
        var bottom = artwork.Glyphs.Min(glyph => glyph.Shape.MinY) - (height - artwork.HeightMm) / 2;
        return Region.Rectangle(left, bottom, width, height);
    }

    /// <summary>The usual panel when none was given: a third of a letter free on every side, at least 100 mm.</summary>
    public static PanelSpec UsualFor(SignArtwork artwork, double tallest, string materialId)
    {
        var margin = Math.Max(100, tallest / 3);
        return new PanelSpec(RoundUp(artwork.WidthMm + 2 * margin), RoundUp(artwork.HeightMm + 2 * margin), materialId);
    }

    /// <summary>The panel letters are cut out of: the one asked for, else the usual one.</summary>
    public static PanelSpec SizeOf(SignSpec spec, SignArtwork artwork)
    {
        var layer = spec.Construction.Layers.FirstOrDefault(layer => layer.Role == LayerRole.Panel);
        var tallest = artwork.Glyphs.Select(glyph => glyph.HeightMm).DefaultIfEmpty().Max();
        return spec.Panel ?? UsualFor(artwork, tallest, layer?.MaterialId ?? "alu-3");
    }

    public static IEnumerable<CutPart> Cut(PanelSpec panel, SignContext context, List<Notice> notices)
    {
        var whole = Around(context.Artwork, panel.WidthMm, panel.HeightMm);
        ReportSize(whole, context.Artwork, notices);
        return Divide(whole, whole, panel.MaterialId, context, notices);
    }

    /// <summary>Cuts a panel, already holed or not, into columns that fit the sheet.</summary>
    public static IEnumerable<CutPart> Divide(Region frame, Region panel, string materialId, SignContext context,
        List<Notice> notices)
    {
        var letters = context.Artwork.Glyphs.Select(glyph => glyph.Shape);
        var (columns, fits) = PanelSeams.Divide(frame, materialId, context.Prices, letters);
        var size = $"{PartNames.Mm(frame.Width)} × {PartNames.Mm(frame.Height)} mm";
        if (!fits)
        {
            notices.Add(new Notice(NoticeLevel.Problem,
                $"Tấm nền {size} cao hơn mọi khổ tấm đang có. Chia biển thành nhiều tấm rồi tính từng tấm."));
        }
        else if (columns.Count > 1)
        {
            notices.Add(new Notice(NoticeLevel.Info,
                $"Tấm nền {size} phải ghép từ {columns.Count} tấm, mối ghép đặt ở khe giữa các chữ khi có thể."));
        }
        return columns.SelectMany((column, i) => CutColumn(panel, frame, column).Select((piece, j) => new CutPart
        {
            Id = columns.Count == 1 && j == 0 ? "N" : j == 0 ? $"N{i + 1}" : $"N{i + 1}-{j + 1}",
            Name = columns.Count == 1 ? "Tấm nền" : $"Tấm nền, phần {i + 1}/{columns.Count}",
            Shape = piece.Move(-piece.MinX, -piece.MinY),
            MaterialId = materialId,
            Color = ColorOf(materialId, context),
            MayTurn = context.Prices.Material(materialId)?.PartsMayTurn ?? true,
        }));
    }

    // A panel behind letters has a color of its own, which the order does not say.
    private static string ColorOf(string materialId, SignContext context) =>
        context.Construction.IsPanel ? context.ColorOf(LayerRole.Panel, materialId) : "";

    public static void ReportSize(Region panel, SignArtwork artwork, List<Notice> notices)
    {
        if (artwork.WidthMm <= panel.Width && artwork.HeightMm <= panel.Height)
            return;
        notices.Add(new Notice(NoticeLevel.Problem,
            $"Chữ {PartNames.Mm(artwork.WidthMm)} × {PartNames.Mm(artwork.HeightMm)} mm không nằm lọt tấm nền "
            + $"{PartNames.Mm(panel.Width)} × {PartNames.Mm(panel.Height)} mm. Tăng khổ tấm nền hoặc thu chữ lại."));
    }

    private static IReadOnlyList<Region> CutColumn(Region panel, Region frame, (double Left, double Right) column) =>
        panel.Intersect(Region.Rectangle(column.Left, frame.MinY, column.Right - column.Left, frame.Height)).Pieces()
            .Where(IsWorthCutting).ToList();

    /// <summary>False for the slivers left between two cut-outs, which nobody can cut or will miss.</summary>
    public static bool IsWorthCutting(Region piece) => !piece.Offset(-ThinnestPieceMm / 2).IsEmpty;

    private static double RoundUp(double value) => Math.Ceiling(value / RoundTo) * RoundTo;
}
