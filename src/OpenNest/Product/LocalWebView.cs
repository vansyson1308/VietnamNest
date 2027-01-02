#nullable enable
using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace OpenNest.Product;

/// <summary>
/// The WebView2 that shows our own help pages and PDFs. They are files on this computer, so it is told not
/// to ask Microsoft's SmartScreen about them or to fetch anything in the background.
/// </summary>
internal static class LocalWebView
{
    private const string QuietArguments =
        "--disable-features=msSmartScreenProtection --disable-background-networking";

    /// <summary>Every window uses this one: WebView2 refuses a second set of options on the same folder.</summary>
    public static Task<CoreWebView2Environment> CreateEnvironmentAsync()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ProductInfo.Name, "WebView2");
        return CoreWebView2Environment.CreateAsync(null, folder, new CoreWebView2EnvironmentOptions(QuietArguments));
    }
}
