using VietnamNest.Shop.Fonts;

namespace VietnamNest.Shop.Tests.Fonts;

public class FontFileTests
{
    [Fact]
    public void Open_ReadsNamesAndMeasures()
    {
        var regular = FontFile.Open(TestFonts.Regular);
        Assert.Equal(("DejaVu Sans", "Book", "DejaVu Sans"), (regular.Family, regular.Style, regular.FullName));
        Assert.Equal((2048, 6253, 400, false),
            (regular.UnitsPerEm, regular.GlyphCount, regular.Weight, regular.IsItalic));
        Assert.Equal(1493, regular.CapHeight);
        Assert.Equal(VietnameseSupport.FullUnicode, regular.Vietnamese);
        var bold = FontFile.Open(TestFonts.Bold);
        Assert.Equal(("DejaVu Sans", "Bold", 700), (bold.Family, bold.Style, bold.Weight));
    }

    [Fact]
    public void Open_ReadsTheFontsShopsUseOnWindows()
    {
        if (!OperatingSystem.IsWindows())
            return;
        var fonts = TestFonts.WindowsFonts().Select(path => FontFile.Open(path)).ToList();
        Assert.True(fonts.Count >= 4, $"Only {fonts.Count} of the usual Windows fonts are here.");
        Assert.All(fonts, font => Assert.Equal(VietnameseSupport.FullUnicode, font.Vietnamese));
        Assert.Contains(fonts, font => font.Family == "Arial");
        // Arial's published cap height is 1466 of 2048.
        Assert.Equal(1466, fonts.Single(font => font.Family == "Arial").CapHeight, 0);
    }

    // FreeType and HarfBuzz give these for the same files at 2048 units to the em.
    [Theory]
    [InlineData(false, "AV", -131)]
    [InlineData(false, "To", -348)]
    [InlineData(false, "LT", -282)]
    [InlineData(false, "VÀ", -131)]
    [InlineData(false, "HH", 0)]
    [InlineData(true, "AV", -139)]
    [InlineData(true, "LT", -339)]
    [InlineData(true, "PA", -188)]
    public void Kerning_MatchesAnotherLayoutEngine(bool isBold, string pair, double expected)
    {
        var font = FontFile.Open(isBold ? TestFonts.Bold : TestFonts.Regular);
        Assert.Equal(expected, font.Kerning(font.GlyphIndex(pair[0]), font.GlyphIndex(pair[1])));
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(4, 0)]
    [InlineData(6, 1)]
    [InlineData(12, 1)]
    public void GlyphIndex_ReadsEveryMapFormat(int format, int encoding)
    {
        var builder = new TestFontBuilder { MapFormat = format, MapEncoding = encoding };
        var page = encoding == 0 ? 0xF000 : 0;
        var block = builder.AddGlyph(TestFontBuilder.Rectangle(0, 0, 10, 10), 20);
        builder.Map(page + 'H', 1).Map(page + 'b', block).Map(page + 0xE9, block);
        var font = Read(builder);
        Assert.Equal(block, font.GlyphIndex('b'));
        Assert.Equal(block, font.GlyphIndex(0xE9));
        Assert.Equal(0, font.GlyphIndex('c'));
        Assert.Equal(0, font.GlyphIndex(0x1EBF));
        Assert.Equal(0, font.GlyphIndex(0x1F600));
    }

    [Fact]
    public void Outline_PlacesPartsOfACompositeGlyph()
    {
        const int words = 1, offsets = 2, scale = 8, more = 0x20, matrix = 0x80;
        var builder = new TestFontBuilder();
        var block = builder.AddGlyph(TestFontBuilder.Rectangle(0, 0, 100, 50), 100);
        var quarterTurn = new[] { 0, 0x4000, -0x4000, 0 };
        var inner = builder.AddGlyph(TestFontBuilder.Composite(
            [words | offsets | more, block, 300, 0],
            [words | offsets | scale, block, 0, 200, 0x2000]), 400, 0);
        var outer = builder.AddGlyph(TestFontBuilder.Composite(
            [words | offsets | more, inner, 0, 0],
            [words | offsets | matrix, block, 600, 0, .. quarterTurn]), 400, 0);
        // The third corner of a second block is put on the first corner of the first one.
        var matched = builder.AddGlyph(TestFontBuilder.Composite(
            [words | offsets | more, block, 0, 0],
            [words, block, 0, 2]), 400, 0);
        var font = Read(builder);

        var shape = font.Outline(outer).ToRegion();
        Assert.Equal(3, shape.Pieces().Count);
        Assert.Equal(5000 + 1250 + 5000, shape.Area, 3);
        Assert.True(shape.Contains(25, 212));
        Assert.True(shape.Contains(575, 90));
        Assert.Equal((0.0, 600.0), (shape.MinX, shape.MaxX));
        var joined = font.Outline(matched).ToRegion();
        Assert.Equal((-100.0, -50.0, 100.0, 50.0), (joined.MinX, joined.MinY, joined.MaxX, joined.MaxY));
    }

    [Fact]
    public void Outline_MovesTheDrawingToItsSideBearing()
    {
        var builder = new TestFontBuilder();
        var glyph = builder.AddGlyph(TestFontBuilder.Rectangle(50, 0, 100, 50), 200, 20);
        Assert.Equal(20, Read(builder).Outline(glyph).ToRegion().MinX);
    }

    [Fact]
    public void Outline_DrawsAContourWithoutAnyPointOnTheCurve()
    {
        var builder = new TestFontBuilder();
        var glyph = builder.AddGlyph(TestFontBuilder.Outline(
            [(-100, -100, false), (-100, 100, false), (100, 100, false), (100, -100, false)]), 200);
        // Four parabolas through the middles of a square's sides: 5/6 of the square.
        Assert.Equal(40000 * 5 / 6.0, Read(builder).Outline(glyph).ToRegion(0.001).Area, 0);
    }

    [Fact]
    public void Open_SaysWhatIsWrongInVietnamese()
    {
        var missing = Assert.Throws<FontException>(() => FontFile.Open(Path.Combine(TestFonts.Folder, "khong-co.ttf")));
        Assert.Contains("Không mở được file font khong-co.ttf", missing.Message);
        Assert.Throws<FontException>(() => FontFile.Open(""));
        Assert.Throws<FontException>(() => FontFile.Open(TestFonts.Regular, 1));
        var notes = new MemoryStream("Không phải font chữ"u8.ToArray());
        var text = Assert.Throws<FontException>(() => FontFile.Read(notes));
        Assert.Contains("không phải font", text.Message);
    }

    private static FontFile Read(TestFontBuilder builder) => FontFile.Read(new MemoryStream(builder.Build()));
}
