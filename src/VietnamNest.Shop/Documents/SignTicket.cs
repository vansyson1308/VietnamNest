using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Documents;

/// <summary>The part of a production ticket about one sign.</summary>
internal sealed class SignTicket(SignBuild sign, PriceBook prices, string numbering)
{
    private const double TallestPicture = 72;

    private readonly SignPicture picture = new(sign);
    private readonly SignPieces pieces = SignPieces.Of(sign);

    private SignSpec Spec => sign.Spec;

    public void Draw(PaperFlow flow)
    {
        flow.Heading($"{numbering}{OrderText.SignName(Spec)}: làm {Spec.Quantity} bộ", 30);
        DrawFacts(flow);
        if (picture.IsEmpty)
            return;
        var height = picture.HeightFor(flow.Width, TallestPicture);
        flow.Need(height);
        picture.DrawCodes(flow.Page, new Box(flow.Left, flow.Y, flow.Width, height), pieces);
        flow.Gap(height + 2);
        DrawPieces(flow);
        DrawLeds(flow);
        DrawStrips(flow);
    }

    private void DrawFacts(PaperFlow flow)
    {
        var letters = picture.Letters;
        flow.Fact("Kiểu chữ", Spec.Construction.Name);
        flow.Fact("Màu mặt", Spec.FaceColor);
        foreach (var line in Spec.Artwork is null ? Spec.Lines : [])
        {
            if (string.IsNullOrWhiteSpace(line.Text))
                continue;
            var font = line.Font is { } choice ? $", font {choice.Family} {choice.Style}".TrimEnd() : "";
            flow.Fact("Dòng chữ", $"“{line.Text.Trim()}” cao {PriceText.Number(line.CapHeightMm)} mm{font}");
        }
        flow.Fact("File hình", Spec.Artwork?.FileName);
        flow.Fact("Phủ bì chữ", OrderText.Size(letters.Width, letters.Height));
        if (SignPicture.PanelOf(sign) is { } panel)
            flow.Fact("Tấm nền", OrderText.Size(panel.Width, panel.Height));
        if (sign.ReturnDepthMm > 0)
        {
            flow.Fact(Spec.Construction.IsPanel ? "Hộp sâu" : "Thành cao",
                $"{PriceText.Number(sign.ReturnDepthMm)} mm");
        }
        if (Spec.Construction.StandoffMm > 0)
            flow.Fact("Cách tường", $"{PriceText.Number(Spec.Construction.StandoffMm)} mm");
    }

    private void DrawPieces(PaperFlow flow)
    {
        flow.Heading("Mảnh chữ và lớp cắt");
        var table = new PrintTable(flow,
        [
            new("Mã", 15),
            new("Mảnh", 0),
            new("Rộng × cao", 36, TextAnchor.Right),
            new("Cắt từ", 62),
            new("SL", 12, TextAnchor.Right),
        ], 8);
        var listed = new HashSet<CutPart>();
        foreach (var group in pieces.Groups)
        {
            var parts = sign.Parts.Where(part => IsLayerOf(group, part)).ToList();
            listed.UnionWith(parts);
            if (Spec.Construction.IsPanel)
                continue;
            table.Row(
            [
                group.Code, PartNames.OfPiece(group), OrderText.PartSize(group.Shape), LayersOf(parts),
                $"{group.Uses.Count * Spec.Quantity}",
            ], boldColumn: 0);
        }
        foreach (var part in sign.Parts.Where(part => !listed.Contains(part)))
        {
            table.Row(
            [
                part.Id, part.Name, OrderText.PartSize(part.Shape), OrderText.MaterialName(part.MaterialId, prices),
                $"{part.Quantity * Spec.Quantity}",
            ], boldColumn: 0);
        }
        flow.Gap(5);
    }

    // The sides have a table of their own.
    private static bool IsLayerOf(PieceGroup group, CutPart part) =>
        part.Id.StartsWith($"{group.Code}-", StringComparison.Ordinal);

    private string LayersOf(List<CutPart> parts) => string.Join("; ", Spec.Construction.Layers
        .Where(layer => parts.Any(part => part.Id.Split('-') is [_, _, [var code, ..], ..]
            && code == PartNames.CodeOf(layer.Role)))
        .Select(layer => $"{PartNames.OfLayer(layer.Role)}: {OrderText.MaterialName(layer.MaterialId, prices)}"));

    private void DrawLeds(PaperFlow flow)
    {
        if (sign.Leds is not { Positions.Count: > 0 } leds)
            return;
        var height = picture.HeightFor(flow.Width, TallestPicture);
        flow.Heading("LED và nguồn, mỗi bộ", height + 20);
        flow.Fact("Module", $"{leds.Positions.Count} cái {MaterialList.ModuleName(leds.ModuleId, prices)}, "
            + $"bước {PriceText.Number(leds.PitchMm)} mm");
        flow.Fact("Đi dây", $"{leds.RunCount} nhánh, đánh số ở module đầu mỗi nhánh");
        var supplies = leds.PowerSupplies.Select(supply =>
            $"{supply.Count} × {MaterialList.PowerName(supply.PowerSupplyId, prices)}");
        flow.Fact("Nguồn", leds.PowerSupplies.Count == 0 ? "chưa có trong bảng giá" : string.Join("; ", supplies));
        flow.Fact("Tải", $"LED {PriceText.Number(leds.Watts, 1)} W, "
            + $"tính cả dự phòng {PriceText.Number(leds.DesignWatts, 1)} W");
        flow.Need(height);
        var module = prices.LedModules.FirstOrDefault(module => module.Id == leds.ModuleId);
        picture.DrawLeds(flow.Page, new Box(flow.Left, flow.Y, flow.Width, height), leds, module);
        flow.Gap(height + 4);
    }

    private void DrawStrips(PaperFlow flow)
    {
        if (sign.Returns.Count == 0)
            return;
        flow.Heading("Thành chữ");
        flow.Paragraph("Điểm gấp đo từ đầu dải, góc + gập sang trái, góc − gập sang phải, nhìn từ trên xuống.",
            TextStyle.Small);
        flow.Gap(1);
        var table = new PrintTable(flow,
        [
            new("Thành", 52),
            new("Dài, mm", 18, TextAnchor.Right),
            new("Cao, mm", 15, TextAnchor.Right),
            new("SL", 10, TextAnchor.Right),
            new("Điểm gấp, mm (góc)", 0),
        ], 7.5);
        foreach (var strip in sign.Returns)
        {
            table.Row(
            [
                strip.Name, PriceText.Number(strip.LengthMm, 1), PriceText.Number(strip.HeightMm, 1),
                $"{Spec.Quantity}", BendsOf(strip),
            ], boldColumn: 1);
        }
        flow.Gap(5);
    }

    private static string BendsOf(ReturnStrip strip) => strip.Bends.Count == 0
        ? "uốn tròn, không gấp"
        : string.Join("; ", strip.Bends.Select(bend => $"{PriceText.Number(bend.AtMm, 1)} "
            + $"({(bend.Degrees < 0 ? "−" : "+")}{PriceText.Number(Math.Abs(bend.Degrees), 0)}°)"));
}
