using OpenNest.Help;
using OpenNest.Product;

namespace OpenNest.WinForms.Tests;

public class ProductInfoTests
{
    /// <summary>A shop that also runs OpenNest must keep its settings apart from this app's.</summary>
    [Fact]
    public void Settings_AreKeptInAFolderOfTheirOwn() => Assert.Equal(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VietnamNest"),
        AppDataDirectory.Path);

    [Fact]
    public void Addresses_AreTheSellersOwnAndFilledInTogether()
    {
        foreach (var address in new[] { ProductInfo.UpdateFeedUrl, ProductInfo.DownloadPageUrl })
            Assert.DoesNotContain("ajisaacs", address, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ProductInfo.UpdateFeedUrl.Length > 0, ProductInfo.DownloadPageUrl.Length > 0);
        Assert.Equal(ProductInfo.UpdateFeedUrl.Length > 0, UpdaterService.IsOffered);
    }

    [Fact]
    public void Credit_NamesOpenNestItsOwnerAndItsLicense()
    {
        foreach (var part in new[] { "OpenNest", "Copyright (c) 2026 AJ Isaacs", "MIT" })
            Assert.Contains(part, ProductInfo.Credit);
    }

    [Theory]
    [InlineData(null, "index.html")]
    [InlineData("", "index.html")]
    [InlineData("lam-bien/", "lam-bien/index.html")]
    [InlineData("/lam-bien/#gia", "lam-bien/index.html")]
    [InlineData("bao-gia.html#vat", "bao-gia.html")]
    public void PageFile_NamesTheFileASiteAddressStandsFor(string? page, string expected) =>
        Assert.Equal(expected, HelpForm.PageFile(page));
}
