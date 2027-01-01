using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Storage;
using VietnamNest.Shop.Tests.Fonts;
using VietnamNest.Shop.Workflows;

namespace VietnamNest.Shop.Tests.Workflows;

/// <summary>A session on an empty shop folder, with signs to order.</summary>
internal sealed class ShopFloor : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), $"vietnamnest-{Guid.NewGuid():N}");

    public ShopFloor()
    {
        Session = new ShopSession(new ShopFolder(Path.Combine(root, "xuong")), new InstalledFonts(null, []));
        CutFolder = Path.Combine(root, "cat");
    }

    public ShopSession Session { get; }
    public string CutFolder { get; }

    public static LayoutOptions Quick { get; } = new() { TimePerMaterial = TimeSpan.FromSeconds(4) };

    /// <summary>A sign of one line for each text, in the bold font the tests carry.</summary>
    public static SignSpec Sign(string construction, params (string Text, double Height)[] lines) => new()
    {
        Construction = SignConstructions.Defaults().First(kind => kind.Id == construction),
        Lines = lines.Select(line => new SignLine
        {
            Text = line.Text,
            CapHeightMm = line.Height,
            Font = TestFonts.Choice(TestFonts.Bold),
        }).ToList(),
    };

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }
}
