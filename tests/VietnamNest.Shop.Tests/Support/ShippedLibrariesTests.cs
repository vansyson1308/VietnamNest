using System.Reflection;

namespace VietnamNest.Shop.Tests.Support;

public sealed class ShippedLibrariesTests
{
    /// <summary>
    /// PDFsharp 6.5 and later are AGPL or paid, and SixLabors.Fonts 2 and later ask companies to pay. An
    /// update must not bring them into an app that is sold: read the license first, then change this test and
    /// PINNED in scripts/third_party_notices.py.
    /// </summary>
    [Theory]
    [InlineData("PdfSharp", 6, 2)]
    [InlineData("SixLabors.Fonts", 1, 0)]
    public void Library_Stays_At_The_Version_That_May_Be_Sold(string name, int major, int minor)
    {
        var version = Assembly.Load(name).GetName().Version!;
        Assert.Equal((major, minor), (version.Major, version.Minor));
    }
}
