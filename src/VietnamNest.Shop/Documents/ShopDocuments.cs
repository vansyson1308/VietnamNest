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
    /// <summary>The quote for the customer. Never shows cost or profit.</summary>
    public static void WriteQuote(Order order, ShopProfile shop, IReadOnlyList<SignBuild> signs, string path) =>
        throw new NotImplementedException();

    /// <summary>What to make and from what, for the workshop. Never shows money.</summary>
    public static void WriteProductionTicket(Order order, ShopProfile shop, IReadOnlyList<SignBuild> signs,
        IReadOnlyList<CutPlan> plans, PriceBook prices, string path) => throw new NotImplementedException();

    /// <summary>What was handed over, for both sides to sign. Never shows money.</summary>
    public static void WriteDeliveryNote(Order order, ShopProfile shop, string path) =>
        throw new NotImplementedException();

    /// <summary>The sign at full size, to tape to the wall and drill through.</summary>
    public static void WriteInstallTemplate(SignBuild sign, ShopProfile shop, TemplateSettings settings,
        string path) => throw new NotImplementedException();

    /// <summary>How many sheets <see cref="WriteInstallTemplate"/> would print.</summary>
    public static TemplateSize MeasureInstallTemplate(SignBuild sign, TemplateSettings settings) =>
        throw new NotImplementedException();

    /// <summary>Stickers for leftover pieces, eight to an A4 sheet.</summary>
    public static void WriteOffcutLabels(IReadOnlyList<Offcut> items, PriceBook prices, string path) =>
        throw new NotImplementedException();

    /// <summary>One page for each sheet, for the worker at the machine.</summary>
    public static void WriteCuttingSheets(Order order, IReadOnlyList<CutPlan> plans, PriceBook prices,
        string path) => throw new NotImplementedException();
}
