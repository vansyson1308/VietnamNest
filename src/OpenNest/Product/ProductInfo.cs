#nullable enable
using System.Linq;
using System.Reflection;

namespace OpenNest.Product
{
    /// <summary>
    /// Who sells this app and where it asks for anything, in one place. Whoever publishes it fills in
    /// the blanks; a blank is left out of the windows, and a blank address is never asked.
    /// </summary>
    internal static class ProductInfo
    {
        public const string Name = Brand.Name;
        public const string FullName = "VietnamNest: làm biển chữ nổi và báo giá cắt laser";

        /// <summary>The MIT license of OpenNest asks for this line in every copy. Never remove it.</summary>
        public const string Credit = "Dựa trên OpenNest, Copyright (c) 2026 AJ Isaacs, giấy phép MIT";

        /// <summary>Phone or Zalo number for help, as shown.</summary>
        public static string SupportPhone => "";

        public static string SupportEmail => "";

        /// <summary>
        /// The https folder holding releases.win.json and the packages scripts/Publish-Windows.ps1 makes,
        /// such as a GitHub repository's /releases/latest/download. Blank: the app never looks for updates.
        /// </summary>
        public static string UpdateFeedUrl => "";

        /// <summary>The page a person downloads the installer from. Fill it in along with the feed.</summary>
        public static string DownloadPageUrl => "";

        /// <summary>
        /// The seller's public key, put in by the build that makes the installer
        /// (<c>-p:LicensePublicKey</c>). Blank: a test copy without limits. See docs/ban-hang.md.
        /// </summary>
        public static string LicensePublicKey { get; } = typeof(ProductInfo).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(entry => entry.Key == nameof(LicensePublicKey))?.Value ?? "";

        public static string Version => UpdaterService.DisplayVersion();

        /// <summary>Errors are written here and sent nowhere.</summary>
        public static string LogFolder => AppDataDirectory.Combine("nhat-ky");

        /// <summary>How to ask for help, or blank while nobody is named.</summary>
        public static string SupportLine => string.Join("  |  ",
            new[] { Labeled("Điện thoại, Zalo", SupportPhone), Labeled("Email", SupportEmail) }
                .Where(part => part.Length > 0));

        private static string Labeled(string label, string value) => value.Length == 0 ? "" : $"{label}: {value}";
    }
}
