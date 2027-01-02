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

    public static string Joined(params string[] parts) =>
        string.Join(" · ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));

    /// <summary>"MST 0101234567", or nothing without a value.</summary>
    public static string Labeled(string label, string value) =>
        string.IsNullOrWhiteSpace(value) ? "" : $"{label} {value}";
}
