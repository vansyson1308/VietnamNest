using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Documents;

/// <summary>What the workshop makes and from what. Money never appears on it.</summary>
internal sealed class TicketDocument(Order order, ShopProfile shop, IReadOnlyList<SignBuild> signs,
    IReadOnlyList<CutPlan> plans, PriceBook prices)
{
    public void Draw(PrintJob job)
    {
        var flow = new PaperFlow(job, OrderText.Joined($"Phiếu sản xuất {order.Number}", order.Customer.Name));
        Letterhead.Draw(flow, shop, "PHIẾU SẢN XUẤT", $"Đơn: {order.Number}",
            OrderText.Labeled("Giao ngày", OrderText.Date(order.DueOn)));
        flow.Fact("Khách hàng", order.Customer.Name);
        flow.Fact("Ghi chú", order.Notes);
        if (order.Laser is { Items.Count: > 0 } laser)
        {
            flow.Fact("Lấy gấp", laser.Rush ? "Có, làm trước" : "");
            flow.Fact("Tấm", laser.SheetCharge == SheetCharge.CustomerSupplied ? "Của khách mang đến" : "");
        }
        flow.Fact("Làm thêm", string.Join("; ", OrderText.TypedLines(order).Select(NameOf)));
        flow.Gap(2);
        DrawWarnings(flow);
        DrawMaterials(flow);
        for (var i = 0; i < signs.Count; i++)
            new SignTicket(signs[i], prices, signs.Count == 1 ? "" : $"{i + 1}. ").Draw(flow);
        DrawLaserItems(flow);
        flow.Gap(4);
        flow.Signatures("GIAO VIỆC", "CẮT", "RÁP, LẮP ĐÈN", "KIỂM TRƯỚC KHI GIAO");
        flow.Finish($"Phiếu sản xuất {order.Number}. File máy chưa thử trên máy thật: cắt thử trên tấm bỏ trước.");
    }

    private static string NameOf(QuoteLine line) => line.Quantity == 1
        ? line.Description
        : $"{line.Description} ({PriceText.Number(line.Quantity)} {line.Unit})";

    private void DrawWarnings(PaperFlow flow)
    {
        var unplaced = plans.SelectMany(plan => plan.Unplaced)
            .Select(part => $"Chưa xếp được {part.Quantity} cái {part.Part.Name}: {part.Reason}");
        var notices = signs.SelectMany(sign => sign.Notices).OrderByDescending(notice => notice.Level)
            .Select(notice => notice.Text);
        var texts = unplaced.Concat(notices).Distinct().ToList();
        if (texts.Count == 0)
            return;
        flow.Heading("Cần nhớ", 8);
        foreach (var text in texts)
        {
            flow.Need(TextStyle.Body.LineMm);
            flow.Page.Circle(flow.Left + 1.2, flow.Y + TextStyle.Body.LineMm / 2, 0.7, Ink.Alert);
            flow.Paragraph(text, TextStyle.Body, 4);
            flow.Gap(0.6);
        }
        flow.Gap(3);
    }

    private void DrawMaterials(PaperFlow flow)
    {
        var rows = new MaterialList(signs, plans, prices).Rows();
        if (rows.Count == 0)
            return;
        flow.Heading("Vật tư cả đơn");
        var table = new PrintTable(flow,
            [new("Vật tư", 0), new("Quy cách", 62), new("Số lượng", 38, TextAnchor.Right)]);
        foreach (var row in rows)
            table.Row([row.Name, row.Detail, row.Amount], boldColumn: 2);
        flow.Gap(5);
    }

    private void DrawLaserItems(PaperFlow flow)
    {
        if (order.Laser is not { Items.Count: > 0 } laser)
            return;
        flow.Heading("Chi tiết cắt laser", 40);
        LaserPictures.Draw(flow, laser.Items);
        var table = new PrintTable(flow,
        [
            new("STT", 10, TextAnchor.Center),
            new("Bản vẽ", 0),
            new("Vật liệu", 48),
            new("Rộng × cao", 38, TextAnchor.Right),
            new("SL", 14, TextAnchor.Right),
        ]);
        for (var i = 0; i < laser.Items.Count; i++)
        {
            var item = laser.Items[i];
            table.Row(
            [
                $"{i + 1}", item.Name, OrderText.MaterialName(item.MaterialId, prices),
                OrderText.PartSize(item.Shape), $"{item.Quantity}",
            ]);
        }
    }
}
