using System.Diagnostics;
using VietnamNest.Shop.Fonts;

namespace VietnamNest.Shop.Tests.Fonts;

public sealed class InstalledFontsTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("shop-fonts").FullName;

    public void Dispose() => Directory.Delete(folder, true);

    [Fact]
    public void List_ReadsTheShopFolderAndSkipsBrokenFiles()
    {
        new TestFontBuilder { Family = "Acme B" }.Save(folder, "b.ttf");
        var inner = Directory.CreateDirectory(Path.Combine(folder, "sub")).FullName;
        new TestFontBuilder { Family = "Acme A" }.Save(inner, "a.TTF");
        File.WriteAllText(Path.Combine(folder, "broken.ttf"), "nothing of a font here");
        File.WriteAllBytes(Path.Combine(folder, "empty.otf"), []);
        File.WriteAllText(Path.Combine(folder, "notes.txt"), "not a font");

        var fonts = new InstalledFonts(folder, [TestFonts.Folder]).List();
        Assert.Equal("Acme A|Acme B|DejaVu Sans|DejaVu Sans", string.Join("|", fonts.Select(font => font.Family)));
        Assert.Equal("Book|Bold", string.Join("|", fonts.Skip(2).Select(font => font.Style)));
        Assert.Equal(VietnameseSupport.None, fonts[0].Vietnamese);
        Assert.Equal(VietnameseSupport.FullUnicode, fonts[2].Vietnamese);
        Assert.Equal(TestFonts.Regular, fonts[2].ToChoice().FilePath);
    }

    [Fact]
    public void List_SeesNewChangedAndRemovedFiles()
    {
        var installed = new InstalledFonts(folder, []);
        Assert.Empty(installed.List());
        var path = new TestFontBuilder { Family = "Acme One" }.Save(folder, "a.ttf");
        Assert.Equal("Acme One", installed.List().Single().Family);
        new TestFontBuilder { Family = "Acme Second" }.Save(folder, "a.ttf");
        Assert.Equal("Acme Second", installed.List().Single().Family);
        File.Delete(path);
        Assert.Empty(installed.List());
    }

    [Fact]
    public void List_ReadsEveryFaceOfACollection()
    {
        // A collection is a list of offsets to whole fonts; offsets inside each count from the file's start.
        var single = new TestFontBuilder { Family = "Acme Set" }.Build();
        const int header = 20;
        var moved = (byte[])single.Clone();
        for (var at = 12 + 8; at < 12 + 16 * single[5]; at += 16)
        {
            var offset = (moved[at] << 24 | moved[at + 1] << 16 | moved[at + 2] << 8 | moved[at + 3]) + header;
            new FontBytes().U32(offset).ToArray().CopyTo(moved, at);
        }
        var path = Path.Combine(folder, "set.ttc");
        File.WriteAllBytes(path, new FontBytes().Text("ttcf").U16(1, 0).U32(2, header, header).Add(moved).ToArray());

        var faces = new InstalledFonts(folder, []).List();
        Assert.Equal(new[] { 0, 1 }, faces.Select(face => face.FaceIndex).ToArray());
        Assert.Equal("Acme Set", FontFile.Open(path, 1).Family);
        Assert.Equal(TestFontBuilder.CapHeight, FontFile.Open(path, 1).CapHeight);
    }

    [Fact]
    public void List_ReadsThreeHundredFontsInUnderTwoSeconds()
    {
        for (var i = 0; i < 150; i++)
        {
            File.Copy(TestFonts.Regular, Path.Combine(folder, $"r{i}.ttf"));
            File.Copy(TestFonts.Bold, Path.Combine(folder, $"b{i}.ttf"));
        }
        var installed = new InstalledFonts(folder, []);
        var watch = Stopwatch.StartNew();
        Assert.Equal(300, installed.List().Count);
        var first = watch.Elapsed;
        watch.Restart();
        Assert.Equal(300, installed.List().Count);
        Assert.True(first < TimeSpan.FromSeconds(2), $"First list: {first}");
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(0.5), $"Second list: {watch.Elapsed}");
    }

    [Fact]
    public void List_FindsTheSystemsFonts()
    {
        var fonts = new InstalledFonts().List();
        if (!OperatingSystem.IsWindows())
            return;
        Assert.Contains(fonts, font => font is { Family: "Arial", Vietnamese: VietnameseSupport.FullUnicode });
        Assert.Contains(fonts, font => font.Family == "Times New Roman" && font.Weight == 700);
        Assert.True(fonts.Count >= 50, $"{fonts.Count}");
    }
}
