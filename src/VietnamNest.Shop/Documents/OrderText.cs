using System.Globalization;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Documents;

/// <summary>Phrases the documents share.</summary>
internal static class OrderText
{
    public static string Date(DateTime date) => date == default ? "" : Date(DateOnly.FromDateTime(date));

    public static string Date(DateOnly? date) =>
        date?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "";

    /// <summary>Whole millimeters: signs, panels and sheets.</summary>
    public static string Size(double width, double height) =>
        $"{PriceText.Number(width, 0)} × {PriceText.Number(height, 0)} mm";

    /// <summary>To a tenth: pieces a worker measures.</summary>
    public static string PartSize(Region shape) =>
        $"{PriceText.Number(shape.Width, 1)} × {PriceText.Number(shape.Height, 1)} mm";

    public static string SignName(SignSpec sign) =>
        QuoteBuilder.NameOf(sign) is { Length: > 0 } name ? $"Biển “{name}”" : "Biển chữ";

    /// <param name="color">As <see cref="Cutting.CutPart.Color"/>.</param>
    public static string MaterialName(string id, PriceBook prices, string color = "") =>
        SheetColors.NameOf(prices.Material(id)?.Name ?? id, color);

    /// <summary>Lines typed by hand: bending, painting, installing. Work to do, and goods to hand over.</summary>
    public static IReadOnlyList<QuoteLine> TypedLines(Order order) => order.Laser is { } laser
        ? laser.Extras
        : order.Quote.Lines.Where(line => line.Unit != QuoteBuilder.SignUnit && !QuoteBuilder.IsMinimumTopUp(line))
            .ToList();

    /// <summary>How the sheets of a cutting job are paid for, in a sentence for the customer.</summary>
    public static string SheetTerms(SheetCharge charge) => charge switch
    {
        SheetCharge.WholeSheets => "Tiền tấm tính theo số tấm nguyên phải mở.",
        SheetCharge.UsedArea => "Tiền tấm tính theo phần dùng cộng hao hụt, tấm thừa của xưởng.",
        _ => "Khách đưa tấm đến, giá chỉ gồm công cắt.",
    };

    public static string Joined(params string[] parts) =>
        string.Join(" · ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));

    /// <summary>"MST 0101234567", or nothing without a value.</summary>
    public static string Labeled(string label, string value) =>
        string.IsNullOrWhiteSpace(value) ? "" : $"{label} {value}";
}
