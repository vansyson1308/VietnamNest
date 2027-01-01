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
            return new ShopWindow(CreateSession());
        }
        catch (ShopDataException error)
        {
            MessageBox.Show(error.Message, "VietnamNest", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }
    }

    private static MainForm CreateNestWindow(string? file)
    {
        var window = new MainForm();
        if (file is not null && File.Exists(file))
            window.Shown += (_, _) => window.OpenNestFile(Path.GetFullPath(file));
        return window;
    }

    private static ShopSession CreateSession()
    {
        var named = Environment.GetEnvironmentVariable(DataVariable);
        var folder = string.IsNullOrWhiteSpace(named) ? ShopFolder.Default() : new ShopFolder(named.Trim());
        return new ShopSession(folder, new InstalledFonts(Path.Combine(folder.Root, FontsName)));
    }
}
