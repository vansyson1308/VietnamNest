using PdfSharp.Drawing;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Documents;

/// <summary>A sign shown on a photo of the customer's house, as a JPEG file, and what it shows.</summary>
public sealed record QuotePhoto(byte[] Jpeg, string Caption);

/// <summary>The quote a customer gets. Nothing here may show cost, profit or the shop's own notes.</summary>
internal sealed class QuoteDocument(Order order, ShopProfile shop, IReadOnlyList<SignBuild> signs,
    IReadOnlyList<QuotePhoto> photos)
{
    private const double TotalsWidth = 92;
    private const double MostClosing = 150;
    private const double GapAboveSignatures = 5;

    // The heading and the two lines under a photo.
    private const double PhotoTextRoom = 26;

    public void Draw(PrintJob job)
    {
        var flow = new PaperFlow(job, OrderText.Joined(shop.Name, $"Báo giá {order.Number}"));
        Letterhead.Draw(flow, shop, "BÁO GIÁ", $"Số: {order.Number}", OrderText.Labeled("Ngày", Day));
        DrawCustomer(flow);
        DrawPictures(flow);
        DrawLines(flow);
        DrawTotals(flow);

        // Nobody signs an empty page: the terms go along when the signatures have to.
        var closing = ClosingHeight(flow.Width);
        if (closing < MostClosing)
            flow.Need(closing);
        DrawTerms(flow);
        flow.Gap(GapAboveSignatures);
        flow.Signatures("KHÁCH HÀNG", "ĐẠI DIỆN XƯỞNG");
        DrawPhotos(flow);
        flow.Finish("Báo giá không thay hóa đơn GTGT.");
    }

    private string Day => OrderText.Date(order.CreatedAt);

    private void DrawCustomer(PaperFlow flow)
    {
        var customer = order.Customer;
        flow.Fact("Khách hàng", customer.Name);
        flow.Fact("Điện thoại", customer.Phone);
        flow.Fact("Địa chỉ", customer.Address);
        flow.Fact("Mã số thuế", customer.TaxCode);
        flow.Fact("Hẹn giao", OrderText.Date(order.DueOn));
        flow.Gap(2);
    }

    private void DrawPictures(PaperFlow flow)
    {
        var pictures = signs.Select(sign => (Sign: sign, Picture: new SignPicture(sign)))
            .Where(item => !item.Picture.IsEmpty).ToList();
        foreach (var (sign, picture) in pictures)
        {
            var height = picture.HeightFor(flow.Width, pictures.Count == 1 ? 78 : 56);
            flow.Need(height + 8);
            picture.DrawFront(flow.Page, new Box(flow.Left, flow.Y, flow.Width, height));
            flow.Gap(height + 1);
            var caption = PrintText.Fit(Caption(sign), TextStyle.Small, flow.Width);
            flow.Page.Text(caption, flow.Left + flow.Width / 2, flow.Y + 2.5, TextStyle.Small, TextAnchor.Center);
            flow.Gap(7);
        }
        if (order.Laser is { Items.Count: > 0 } laser)
            LaserPictures.Draw(flow, laser.Items);
    }

    private static string Caption(SignBuild sign) => OrderText.Joined(OrderText.SignName(sign.Spec),
        sign.Spec.Construction.Name, sign.ReturnDepthMm > 0 && !sign.Spec.Construction.IsPanel
            ? $"thành cao {PriceText.Number(sign.ReturnDepthMm)} mm"
            : "", "kích thước mm");

    private void DrawLines(PaperFlow flow)
    {
        var table = new PrintTable(flow,
        [
            new("STT", 10, TextAnchor.Center),
            new("Hạng mục", 0),
            new("ĐVT", 17, TextAnchor.Center),
            new("SL", 16, TextAnchor.Right),
            new("Đơn giá", 28, TextAnchor.Right),
            new("Thành tiền", 31, TextAnchor.Right),
        ]);
        for (var i = 0; i < order.Quote.Lines.Count; i++)
        {
            var line = order.Quote.Lines[i];
            table.Row(
            [
                $"{i + 1}", line.Description, line.Unit, PriceText.Number(line.Quantity),
                VietnameseMoney.Format(line.UnitPriceVnd), VietnameseMoney.Format(line.AmountVnd),
            ]);
        }
        if (order.Laser is { Items.Count: > 0 } laser)
        {
            flow.Gap(1.5);
            flow.Paragraph(OrderText.SheetTerms(laser.SheetCharge), TextStyle.Small);
        }
    }

    private void DrawTotals(PaperFlow flow)
    {
        var quote = order.Quote;
        var rows = new List<(string Label, long Amount)>();
        if (quote.DiscountVnd != 0)
        {
            rows.Add(("Cộng", quote.SubtotalVnd));
            rows.Add((QuoteBuilder.DiscountName(quote), -quote.DiscountVnd));
        }
        if (quote.VatPercent is { } percent)
        {
            rows.Add(("Trước thuế", quote.BeforeTaxVnd));
            rows.Add(($"VAT {percent}%", quote.VatVnd));
        }
        // The total, its words and the remarks on it stay on one page.
        var signatures = HasTerms ? 0 : ClosingHeight(flow.Width);
        flow.Need(rows.Count * 5.5 + 30 + signatures);
        flow.Gap(1.5);
        var left = flow.Right - TotalsWidth;
        foreach (var (label, amount) in rows)
        {
            flow.Page.TextAt(label, left, flow.Y + 2.7, TextStyle.Body with { Color = Ink.Muted });
            flow.Page.TextAt(VietnameseMoney.Format(amount), flow.Right - 1.6, flow.Y + 2.7, TextStyle.Body,
                TextAnchor.Right);
            flow.Gap(5.5);
        }
        DrawGrandTotal(flow, left);
        flow.Paragraph($"Bằng chữ: {VietnameseMoney.InWords(quote.TotalVnd)}.", TextStyle.Strong);
        if (quote.VatPercent is null)
            flow.Paragraph("Giá không tách VAT.", TextStyle.Body);
        if (order.UsesSamplePrices)
        {
            flow.Paragraph("Theo bảng giá mẫu, xưởng chưa xác nhận giá.",
                TextStyle.Body with { Bold = true, Color = Ink.Alert });
        }
        flow.Gap(4);
    }

    private void DrawGrandTotal(PaperFlow flow, double left)
    {
        const double height = 10;
        flow.Gap(1);
        flow.Page.Rectangle(new Box(left - 3, flow.Y, flow.Right - left + 3, height), Ink.Tint);
        var style = new TextStyle(12, true, Ink.Accent);
        flow.Page.TextAt("TỔNG CỘNG", left, flow.Y + height / 2, style with { Points = 9.5 });
        flow.Page.TextAt(VietnameseMoney.Format(order.Quote.TotalVnd), flow.Right - 1.6, flow.Y + height / 2, style,
            TextAnchor.Right);
        flow.Gap(height + 3);
    }

    /// <summary>After the signatures, on pages of their own: a picture shows, the lines before it count.</summary>
    private void DrawPhotos(PaperFlow flow)
    {
        for (var i = 0; i < photos.Count; i++)
        {
            using var image = XImage.FromStream(new MemoryStream(photos[i].Jpeg, 0, photos[i].Jpeg.Length, false, true));
            var tallest = PaperFlow.FullRoom - PhotoTextRoom;
            var scale = Math.Min(flow.Width / image.PixelWidth, tallest / image.PixelHeight);
            var (width, height) = (image.PixelWidth * scale, image.PixelHeight * scale);
            if (i == 0)
                flow.NewPage();
            flow.Need(height + PhotoTextRoom);
            flow.Heading("Phối cảnh trên ảnh mặt tiền", height);
            flow.Page.Image(image, new Box(flow.Left + (flow.Width - width) / 2, flow.Y, width, height));
            flow.Gap(height + 1.5);
            flow.Paragraph(photos[i].Caption, TextStyle.Strong);
            flow.Paragraph("Hình minh hoạ, màu sắc và ánh sáng thật có thể khác đôi chút.", TextStyle.Small);
            flow.Gap(6);
        }
    }

    private bool HasTerms => !string.IsNullOrWhiteSpace(shop.QuoteTerms + shop.PaymentNote);

    private double ClosingHeight(double width)
    {
        const double headingAndGap = 10;
        var notes = new[] { shop.QuoteTerms, shop.PaymentNote }.Where(text => !string.IsNullOrWhiteSpace(text))
            .Sum(text => headingAndGap + PrintText.Wrap(text, TextStyle.Body, width).Count * TextStyle.Body.LineMm);
        return notes + GapAboveSignatures + PaperFlow.SignaturesHeight;
    }

    private void DrawTerms(PaperFlow flow)
    {
        DrawNote(flow, "Điều kiện", shop.QuoteTerms);
        DrawNote(flow, "Thanh toán", shop.PaymentNote);
    }

    private static void DrawNote(PaperFlow flow, string heading, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;
        flow.Heading(heading, 8);
        flow.Paragraph(text, TextStyle.Body);
        flow.Gap(3);
    }
}
