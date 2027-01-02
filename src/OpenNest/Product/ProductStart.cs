#nullable enable
using OpenNest.Localization;

namespace OpenNest.Product;

/// <summary>What this edition sets up before any window opens.</summary>
internal static class ProductStart
{
    /// <summary>Call it first, before the language is chosen or a control is created.</summary>
    public static void Prepare()
    {
        CrashGuard.Start();
        if (System.Environment.GetEnvironmentVariable("VIETNAMNEST_DPI") == "gdi")
            System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.DpiUnawareGdiScaled);
        Tr.NameProduct(ProductInfo.Name);
    }
}
