using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Storage;

namespace VietnamNest.Shop.Documents;

/// <summary>
/// The papers a shop prints, each written whole to a PDF file that replaces any older one.
/// Throws <see cref="ShopDataException"/> with a Vietnamese message when the file cannot be written.
/// </summary>
public static class ShopDocuments
{
    /// <summary>The quote for the customer. Never shows cost, profit or the order's own notes.</summary>
    /// <param name="photos">The signs on photos of the customer's house, one after another at the end.</param>
    public static void WriteQuote(Order order, ShopProfile shop, IReadOnlyList<SignBuild> signs, string path,
        IReadOnlyList<QuotePhoto>? photos = null) =>
        PrintJob.Write(path, $"Báo giá {order.Number}", new QuoteDocument(order, shop, signs, photos ?? []).Draw);

    /// <summary>What to make and from what, for the workshop. Never shows money.</summary>
    public static void WriteProductionTicket(Order order, ShopProfile shop, IReadOnlyList<SignBuild> signs,
        IReadOnlyList<CutPlan> plans, PriceBook prices, string path) =>
        PrintJob.Write(path, $"Phiếu sản xuất {order.Number}",
            new TicketDocument(order, shop, signs, plans, prices).Draw);

    /// <summary>What was handed over, for both sides to sign. Has no column for money.</summary>
    public static void WriteDeliveryNote(Order order, ShopProfile shop, string path) =>
        PrintJob.Write(path, $"Phiếu giao hàng {order.Number}", new DeliveryDocument(order, shop).Draw);

    /// <summary>The sign at full size, to tape to the wall and drill through.</summary>
    /// <exception cref="ArgumentException">
    /// The sign is empty or the roll is too narrow; the message is Vietnamese.
    /// </exception>
    public static void WriteInstallTemplate(SignBuild sign, ShopProfile shop, TemplateSettings settings,
        string path)
    {
        var template = new InstallTemplate(sign, shop, settings);
        PrintJob.Write(path, $"Dưỡng lắp {QuoteBuilder.NameOf(sign.Spec)}", template.Draw);
    }

    /// <summary>
    /// How many sheets <see cref="WriteInstallTemplate"/> prints, without the page that shows how A4 or A3
    /// sheets join.
    /// </summary>
    public static TemplateSize MeasureInstallTemplate(SignBuild sign, TemplateSettings settings) =>
        InstallTemplate.Measure(sign, settings);

    /// <summary>Stickers for leftover pieces, eight to an A4 sheet.</summary>
    public static void WriteOffcutLabels(IReadOnlyList<Offcut> items, PriceBook prices, string path)
    {
        if (items.Count == 0)
            throw new ArgumentException("Chưa chọn tấm thừa nào để in tem.");
        PrintJob.Write(path, "Tem tấm thừa", new OffcutLabels(items, prices).Draw);
    }

    /// <summary>One page for each sheet, for the worker at the machine.</summary>
    public static void WriteCuttingSheets(Order order, IReadOnlyList<CutPlan> plans, PriceBook prices,
        string path) =>
        PrintJob.Write(path, $"Phiếu cắt {order.Number}", new CuttingSheets(order, plans, prices).Draw);
}
