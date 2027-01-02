using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Storage;
using VietnamNest.Shop.Workflows;

namespace VietnamNest.Shop.UiTests;

/// <summary>A shop in a temporary folder, empty until a test fills it.</summary>
internal sealed class TestShop : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), $"vietnamnest-ui-{Guid.NewGuid():N}");

    public TestShop()
    {
        var fonts = new InstalledFonts(Path.Combine(AppContext.BaseDirectory, "Fonts"));
        Session = new ShopSession(new ShopFolder(root), fonts);
    }

    public ShopSession Session { get; }

    /// <summary>A font with every Vietnamese letter that is the same on every computer.</summary>
    public FontChoice BoldFont => Session.Fonts.List()
        .First(font => font.Family == "DejaVu Sans" && font.Style == "Bold").ToChoice();

    public void Dispose()
    {
        try
        {
            Directory.Delete(root, recursive: true);
        }
        catch (IOException)
        {
            // A scanner may still hold a file; the system cleans its temporary folder.
        }
    }
}
