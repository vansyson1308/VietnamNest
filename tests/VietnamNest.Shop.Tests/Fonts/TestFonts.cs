using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Tests.Fonts;

/// <summary>Font files the tests read: two shipped beside them, and what Windows brings along.</summary>
internal static class TestFonts
{
    public static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Fonts");
    public static readonly string Regular = Path.Combine(Folder, "DejaVuSans.ttf");
    public static readonly string Bold = Path.Combine(Folder, "DejaVuSans-Bold.ttf");

    /// <summary>Arial, Times New Roman, Tahoma, Segoe UI and Verdana.</summary>
    private static readonly string[] WindowsNames =
        ["arial.ttf", "times.ttf", "tahoma.ttf", "segoeui.ttf", "verdana.ttf"];

    private static readonly string[] WindowsBoldNames = ["arialbd.ttf", "timesbd.ttf", "tahomabd.ttf", "verdanab.ttf"];

    private static readonly string[] LinuxPaths =
    [
        "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",
        "/usr/share/fonts/truetype/liberation/LiberationSerif-Regular.ttf",
        "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf",
    ];

    public static IEnumerable<string> WindowsFonts() => InWindows(WindowsNames);

    /// <summary>Every font with the whole Vietnamese alphabet these tests can find on this computer.</summary>
    public static IEnumerable<string> Vietnamese() =>
        [Regular, Bold, .. WindowsFonts(), .. InWindows(WindowsBoldNames), .. LinuxPaths.Where(File.Exists)];

    public static FontChoice Choice(string path) => new("", "", path);

    public static ShapedText Shape(string path, string text, double capHeight = 100) =>
        new TextShaper().Shape([new SignLine { Text = text, Font = Choice(path), CapHeightMm = capHeight }]);

    public static Region Draw(string path, char letter, double capHeight = 100) =>
        Shape(path, letter.ToString(), capHeight).Artwork.Glyphs.Single().Shape;

    private static IEnumerable<string> InWindows(string[] names) => OperatingSystem.IsWindows()
        ? names.Select(name => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), name))
            .Where(File.Exists)
        : [];
}
