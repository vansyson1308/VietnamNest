using System.Globalization;
using System.Text;
using VietnamNest.Shop.Documents;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Orders;

/// <summary>A quote as a short message to paste into Zalo. Never holds cost or profit.</summary>
public static class QuoteMessage
{
    private const int MostLines = 8;

    /// <param name="validUntil">Last day the price holds; left out when the shop has not said.</param>
    public static string For(Order order, ShopProfile shop, DateOnly? validUntil = null)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(shop);
        var text = new StringBuilder();
        text.AppendLine(Heading(order, shop));
        foreach (var line in Work(order))
            text.AppendLine($"- {line}");
        if (order.Quote.DiscountVnd > 0)
            text.AppendLine($"Đã trừ {LowerFirst(QuoteBuilder.DiscountName(order.Quote))}.");
        text.AppendLine($"Tổng: {VietnameseMoney.Format(order.Quote.TotalVnd)}{TaxNote(order.Quote)}");
        if (order.UsesSamplePrices)
            text.AppendLine("Giá tạm tính, xưởng sẽ báo lại giá chính thức.");
        if (order.DueOn is { } due)
            text.AppendLine($"Hẹn giao: {Day(due)}");
        if (validUntil is { } last)
            text.AppendLine($"Giá giữ đến hết ngày {Day(last)}");
        if (shop.Phone.Trim().Length > 0)
            text.AppendLine($"Liên hệ: {shop.Phone.Trim()}");
        return text.ToString().TrimEnd().ReplaceLineEndings("\n");
    }

    private static string LowerFirst(string text) => char.ToLowerInvariant(text[0]) + text[1..];

    private static string Heading(Order order, ShopProfile shop)
    {
        var from = shop.Name.Trim() is { Length: > 0 } name ? $"{name} gửi báo giá" : "Báo giá";
        var number = order.Number.Length > 0 ? $" {order.Number}" : "";
        var customer = order.Customer.Name.Trim() is { Length: > 0 } who ? $", khách {who}" : "";
        return from + number + customer;
    }

    /// <summary>What is being made, without the amounts of each step: a customer compares totals.</summary>
    private static List<string> Work(Order order)
    {
        var typed = OrderText.TypedLines(order).Select(line => line.Description);
        var work = order.Signs.Select(NameOf).Concat(Cutting(order)).Concat(typed).Where(line => line.Length > 0)
            .ToList();
        if (work.Count <= MostLines)
            return work;
        return [.. work.Take(MostLines - 1), $"và {work.Count - MostLines + 1} mục khác"];
    }

    private static string NameOf(Signs.SignSpec sign)
    {
        var copies = sign.Quantity > 1 ? $", {sign.Quantity} bộ" : "";
        return $"Biển “{QuoteBuilder.NameOf(sign)}”, {sign.Construction.Name}{copies}";
    }

    private static IEnumerable<string> Cutting(Order order)
    {
        if (order.Laser is not { Items.Count: > 0 } job)
            yield break;
        var pieces = job.Items.Sum(item => item.Quantity);
        var drawings = job.Items.Count;
        yield return job.Items.Count == 1
            ? $"Cắt {job.Items[0].Name}: {pieces} cái"
            : $"Cắt {drawings} loại chi tiết, tổng {pieces} cái";
        if (job.SheetCharge == SheetCharge.CustomerSupplied)
            yield return "Khách mang tấm đến";
    }

    private static string TaxNote(Quote quote) => quote.VatPercent switch
    {
        null => " (chưa tách VAT)",
        0 => "",
        { } percent => $" (đã gồm VAT {percent}%)",
    };

    private static string Day(DateOnly day) => day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}
