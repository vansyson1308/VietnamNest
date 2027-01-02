#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenNest.Product.Pages.Mockups;
using VietnamNest.Shop.Documents;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Storage;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product;

/// <summary>The papers an order can be printed as.</summary>
internal enum PrintKind
{
    Quote,
    ProductionTicket,
    CuttingSheets,
    DeliveryNote,
}

/// <summary>Writes an order's papers as PDF files in the shop's own folder, one folder for each order.</summary>
internal sealed class OrderPrints(ShopSession session)
{
    internal const string FolderName = "ban-in";

    public static string NameOf(PrintKind kind) => kind switch
    {
        PrintKind.Quote => "Báo giá",
        PrintKind.ProductionTicket => "Phiếu sản xuất",
        PrintKind.CuttingSheets => "Phiếu cắt từng tấm",
        _ => "Phiếu giao hàng",
    };

    /// <summary>Why a paper cannot be printed yet, or null when it can.</summary>
    public static string? WhyNot(PrintKind kind, Order order) =>
        kind == PrintKind.CuttingSheets && order.CutPlans.All(plan => plan.Sheets.Count == 0)
            ? "Đơn chưa xếp tấm. Mở đơn rồi bấm Xếp tấm trước."
            : null;

    /// <summary>Writes one paper of a saved order and returns its path. Slow enough to run in the background.</summary>
    public string Write(PrintKind kind, Order order)
    {
        var shop = session.Profiles.Load().Value;
        var prices = session.Prices;
        return WriteFile(order.Number, NameOf(kind), path =>
        {
            switch (kind)
            {
                case PrintKind.Quote:
                    var builds = BuildsOf(order);
                    ShopDocuments.WriteQuote(order, shop, builds, path,
                        MockupPictures.ForQuote(session, order, builds));
                    break;
                case PrintKind.ProductionTicket:
                    ShopDocuments.WriteProductionTicket(order, shop, BuildsOf(order), order.CutPlans, prices, path);
                    break;
                case PrintKind.CuttingSheets:
                    ShopDocuments.WriteCuttingSheets(order, order.CutPlans, prices, path);
                    break;
                default:
                    ShopDocuments.WriteDeliveryNote(order, shop, path);
                    break;
            }
        });
    }

    /// <summary>The full-size template to drill through for one sign of the order.</summary>
    public string WriteTemplate(Order order, SignBuild sign, TemplateSettings settings)
    {
        var shop = session.Profiles.Load().Value;
        var place = order.Signs.Count > 1 ? $" {IndexOf(order, sign) + 1}" : "";
        return WriteFile(order.Number, $"Dưỡng lắp{place}",
            path => ShopDocuments.WriteInstallTemplate(sign, shop, settings, path));
    }

    public string WriteLabels(IReadOnlyList<Offcut> items) =>
        WriteFile("tem-tam-thua", $"Tem {items[0].Code}",
            path => ShopDocuments.WriteOffcutLabels(items, session.Prices, path));

    public IReadOnlyList<SignBuild> BuildsOf(Order order) => order.Signs.Count == 0
        ? []
        : order.Signs.Select(sign => session.DraftSign(sign, order.Customer).Build).ToList();

    private static int IndexOf(Order order, SignBuild sign) =>
        Enumerable.Range(0, order.Signs.Count).FirstOrDefault(i => order.Signs[i] == sign.Spec);

    /// <summary>
    /// A paper still open in a PDF reader cannot be replaced, so the new one gets the next free name.
    /// </summary>
    private string WriteFile(string group, string name, Action<string> write)
    {
        var folder = Path.Combine(session.Folder.Root, FolderName, group);
        Directory.CreateDirectory(folder);
        for (var copy = 1; ; copy++)
        {
            var path = Path.Combine(folder, copy == 1 ? $"{group} {name}.pdf" : $"{group} {name} ({copy}).pdf");
            try
            {
                write(path);
                return path;
            }
            catch (ShopDataException) when (copy < 20 && File.Exists(path))
            {
            }
        }
    }
}
