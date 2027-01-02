using System.Diagnostics;
using VietnamNest.Shop.Fonts;

namespace VietnamNest.Shop.Tests.Fonts;

[Collection(TimedTests.Name)]
public class DamagedFontTests
{
    private const string Letters = "HAếộƯđg%";

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Read_OfDamagedBytes_OnlyEverReportsAFontError(int seed)
    {
        var whole = File.ReadAllBytes(TestFonts.Regular);
        var random = new Random(seed);
        var watch = Stopwatch.StartNew();
        for (var round = 0; round < 60; round++)
        {
            var bytes = (byte[])whole.Clone();
            // Half the damage goes to the directory and headers, where it does the most.
            for (var i = 0; i < 40; i++)
                bytes[random.Next(i % 2 == 0 ? 4096 : bytes.Length)] = (byte)random.Next(256);
            Use(bytes);
        }
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"{watch.Elapsed}");
    }

    [Fact]
    public void Read_OfACutFile_OnlyEverReportsAFontError()
    {
        var whole = File.ReadAllBytes(TestFonts.Regular);
        foreach (var length in new[] { 0, 3, 11, 12, 100, 400, 5000, 100_000, 500_000, whole.Length - 1 })
            Use(whole[..length]);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void Read_OfDamagedPostScriptFont_OnlyEverReportsAFontError(int seed)
    {
        var whole = PostScriptFontTests.EveryCurveFont();
        var random = new Random(seed);
        for (var round = 0; round < 400; round++)
        {
            var bytes = (byte[])whole.Clone();
            for (var i = 0; i < 4; i++)
                bytes[random.Next(bytes.Length)] = (byte)random.Next(256);
            Use(bytes);
        }
    }

    [Fact]
    public void Outline_OfAGlyphMadeOfItself_ReportsAFontError()
    {
        const int wordOffsets = 3, more = 0x20;
        var builder = new TestFontBuilder();
        var self = builder.AddGlyph(TestFontBuilder.Composite(
            [wordOffsets | more, 2, 0, 0], [wordOffsets | more, 2, 0, 0], [wordOffsets, 2, 0, 0]), 100, 0);
        Assert.Equal(2, self);
        var font = FontFile.Read(new MemoryStream(builder.Build()));
        Assert.Throws<FontException>(() => font.Outline(self));
    }

    private static void Use(byte[] bytes)
    {
        try
        {
            var font = FontFile.Read(new MemoryStream(bytes));
            _ = font.CapHeight;
            foreach (var letter in Letters)
            {
                _ = LetterComposer.Compose(font, letter.ToString());
                _ = font.Kerning(font.GlyphIndex(letter), font.GlyphIndex('T'));
            }
        }
        catch (FontException error)
        {
            Assert.NotEmpty(error.Message);
        }
    }
}
