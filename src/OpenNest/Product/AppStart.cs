#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Forms;
using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Storage;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product;

/// <summary>Chooses the window to open: the shop, or the original nesting window on its own.</summary>
internal static class AppStart
{
    /// <summary>"nest" opens the original window, for its help captures and smoke tests.</summary>
    internal const string StartVariable = "OPENNEST_START";

    /// <summary>Another folder for the shop's data, for tests and captures.</summary>
    internal const string DataVariable = "VIETNAMNEST_DATA";

    private const string FontsName = "font";

    internal static bool WantsNestWindow(IReadOnlyList<string> arguments, string? startVariable) =>
        string.Equals(startVariable?.Trim(), "nest", StringComparison.OrdinalIgnoreCase)
        || arguments.Contains("--nest", StringComparer.OrdinalIgnoreCase)
        || NestFileIn(arguments) is not null;

    internal static string? NestFileIn(IReadOnlyList<string> arguments) => arguments.FirstOrDefault(argument =>
        argument.EndsWith(".nest", StringComparison.OrdinalIgnoreCase));

    internal static Form? CreateWindow(IReadOnlyList<string> arguments)
    {
        if (WantsNestWindow(arguments, Environment.GetEnvironmentVariable(StartVariable)))
            return CreateNestWindow(NestFileIn(arguments));
        try
        {
            return CreateShopWindow();
        }
        catch (ShopDataException error)
        {
            Tell(error.Message);
            return null;
        }
    }

    private static ShopWindow? CreateShopWindow()
    {
        var folder = DataFolder();
        if (RunningCopy.Claim(folder.Root, out var isSilent) is not { } copy)
        {
            if (isSilent)
                Tell("VietnamNest đang mở sẵn nhưng không trả lời. Tìm cửa sổ đó ở thanh dưới màn hình và đóng lại, "
                    + "hoặc khởi động lại máy, rồi mở app.");
            return null;
        }
        var window = new ShopWindow(CreateSession(folder));
        window.Disposed += (_, _) => copy.Dispose();
        window.HandleCreated += (_, _) => copy.Show(window);
        return window;
    }

    private static void Tell(string message) =>
        MessageBox.Show(message, ProductInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    private static MainForm CreateNestWindow(string? file)
    {
        var window = new MainForm();
        if (file is not null && File.Exists(file))
            window.Shown += (_, _) => window.OpenNestFile(Path.GetFullPath(file));
        return window;
    }

    private static ShopFolder DataFolder()
    {
        var named = Environment.GetEnvironmentVariable(DataVariable);
        return string.IsNullOrWhiteSpace(named) ? ShopFolder.Default() : new ShopFolder(named.Trim());
    }

    private static ShopSession CreateSession(ShopFolder folder) =>
        new(folder, new InstalledFonts(Path.Combine(folder.Root, FontsName)));
}
