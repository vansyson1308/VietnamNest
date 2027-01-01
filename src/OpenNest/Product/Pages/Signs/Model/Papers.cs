#nullable enable
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using VietnamNest.Shop.Documents;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Storage;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product.Pages.Signs.Model;

/// <summary>Writes the papers of an order into its own folder, where they can be sent or printed from.</summary>
public sealed class Papers(ShopSession session, Action<string>? open = null)
{
    private readonly Action<string> open = open ?? (path => Open(path));

    public string FolderOf(Order order) => Path.Combine(session.Folder.Root, "ban-in", order.Number);

    public string Quote(SignDesk desk) =>
        Write(desk, "bao-gia", path => ShopDocuments.WriteQuote(desk.Order!, Shop, desk.Builds, path));

    public string Ticket(SignDesk desk) => Write(desk, "phieu-san-xuat", path =>
        ShopDocuments.WriteProductionTicket(desk.Order!, Shop, desk.Builds, desk.Order!.CutPlans, session.Prices,
            path));

    public string CuttingSheets(SignDesk desk) => Write(desk, "phieu-cat", path =>
        ShopDocuments.WriteCuttingSheets(desk.Order!, desk.Order!.CutPlans, session.Prices, path));

    public string DeliveryNote(SignDesk desk) =>
        Write(desk, "phieu-giao", path => ShopDocuments.WriteDeliveryNote(desk.Order!, Shop, path));

    public string InstallTemplate(SignDesk desk, SignBuild sign, TemplateSettings settings) =>
        Write(desk, $"duong-lap-{desk.Input.Current + 1}", path =>
        {
            try
            {
                ShopDocuments.WriteInstallTemplate(sign, Shop, settings, path);
            }
            catch (ArgumentException error)
            {
                throw new ShopDataException(DataFault.Blocked, error.Message, path, error);
            }
        });

    /// <summary>Opens a file or folder in the program Windows has for it. False when there is none.</summary>
    public static bool Open(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
            return true;
        }
        catch (Exception error) when (error is Win32Exception or FileNotFoundException or InvalidOperationException)
        {
            return false;
        }
    }

    private ShopProfile Shop => session.Profiles.Load().Value;

    private string Write(SignDesk desk, string name, Action<string> write)
    {
        var folder = FolderOf(desk.Order!);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"{desk.Order!.Number}-{name}.pdf");
        try
        {
            write(path);
        }
        catch (ShopDataException) when (File.Exists(path))
        {
            // The last one is still open in a PDF reader.
            path = Path.Combine(folder, $"{desk.Order!.Number}-{name}-{Directory.GetFiles(folder).Length + 1}.pdf");
            write(path);
        }
        open(path);
        return path;
    }
}
