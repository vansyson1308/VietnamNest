using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Documents;

/// <summary>
/// What is handed over. It follows the columns of the official goods issue form but leaves the money out,
/// because drivers and doormen carry and sign it.
/// </summary>
internal sealed class DeliveryDocument(Order order, ShopProfile shop)
{
    private sealed record Goods(string Name, string Unit, double Quantity);

    public void Draw(PrintJob job)
    {
        var flow = new PaperFlow(job, OrderText.Joined(shop.Name, $"Phiếu giao hàng {order.Number}"));
        Letterhead.Draw(flow, shop, "PHIẾU GIAO HÀNG", $"Theo đơn: {order.Number}",
            "Ngày ...... tháng ...... năm 20......");
        flow.Fact("Người nhận hàng", order.Customer.Name);
        flow.Fact("Điện thoại", order.Customer.Phone);
        flow.Fact("Giao tại", order.Customer.Address);
        flow.Fact("Lý do xuất", $"Giao hàng theo đơn {order.Number}");
        flow.Gap(2);
        DrawGoods(flow);
        flow.Gap(3);
        flow.Paragraph("Thiếu hoặc hỏng thì ghi vào cột Ghi chú trước khi ký.", TextStyle.Body);
        flow.Gap(7);
        flow.Signatures("NGƯỜI LẬP PHIẾU", "NGƯỜI GIAO HÀNG", "NGƯỜI NHẬN HÀNG");
        flow.Finish("Phiếu giao hàng không thay hóa đơn GTGT.");
    }

    private void DrawGoods(PaperFlow flow)
    {
        var table = new PrintTable(flow,
        [
            new("STT", 10, TextAnchor.Center),
            new("Tên hàng, quy cách", 0),
            new("ĐVT", 17, TextAnchor.Center),
            new("SL đặt", 17, TextAnchor.Right),
            new("Thực giao", 21, TextAnchor.Right),
            new("Ghi chú", 34),
        ]);
        var goods = ListGoods();
        for (var i = 0; i < goods.Count; i++)
        {
            var item = goods[i];
            table.Row([$"{i + 1}", item.Name, item.Unit, PriceText.Number(item.Quantity), "............", ""]);
        }
    }

    private List<Goods> ListGoods()
    {
        if (order.Laser is not { } laser)
        {
            return order.Quote.Lines.Where(line => !QuoteBuilder.IsMinimumTopUp(line))
                .Select(line => new Goods(line.Description, line.Unit, line.Quantity)).ToList();
        }
        // The quote of a cutting order lists meters and pierces; the customer receives pieces.
        return
        [
            .. order.Signs.Select(sign => new Goods(OrderText.SignName(sign), "bộ", sign.Quantity)),
            .. laser.Items.Select(item =>
                new Goods($"{item.Name}, {OrderText.PartSize(item.Shape)}", "cái", item.Quantity)),
            .. OrderText.TypedLines(order).Select(line => new Goods(line.Description, line.Unit, line.Quantity)),
        ];
    }
}
