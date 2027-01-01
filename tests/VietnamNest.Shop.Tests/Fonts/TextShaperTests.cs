using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Tests.Fonts;

public class TextShaperTests
{
    private const double Close = 0.01;

    // DejaVu Sans: 2048 units to the em, capitals 1493 high.
    private const double UnitsPerCap = 1493;

    [Fact]
    public void Shape_MakesPlainCapitalsTheAskedHeight()
    {
        foreach (var path in TestFonts.Vietnamese())
        {
            var artwork = TestFonts.Shape(path, "H", 250).Artwork;
            Assert.InRange(artwork.HeightMm, 250 - Close, 250 + Close);
            Assert.Equal(0, artwork.Glyphs[0].Shape.MinX, 3);
            Assert.Equal(0, artwork.Glyphs[0].Shape.MinY, 3);
        }
    }

    [Fact]
    public void Shape_LetsMarksStandAboveAndBelow()
    {
        var plain = TestFonts.Shape(TestFonts.Regular, "AH", 300).Artwork;
        var marked = TestFonts.Shape(TestFonts.Regular, "ẬH", 300).Artwork;
        Assert.Equal(300, plain.HeightMm, 2);
        Assert.True(marked.HeightMm > 380);
        // The H stays 300 high and stands on the line, above the lowest point of the dot.
        Assert.Equal(300, marked.Glyphs[1].Shape.Height, 2);
        Assert.Equal(0, marked.Glyphs[0].Shape.MinY, 3);
        Assert.True(marked.Glyphs[1].Shape.MinY > 30);
        Assert.All(marked.Glyphs, glyph => Assert.Equal(300, glyph.HeightMm));
    }

    // Widths from FreeType and HarfBuzz at 2048 units to the em: pen travel from the first to the second letter.
    [Theory]
    [InlineData("AV", 2671 - 1401)]
    [InlineData("LT", 2110 - 1251)]
    [InlineData("HH", 3080 - 1540)]
    public void Shape_SpacesLettersByAdvanceAndKerning(string text, double units)
    {
        var font = FontFile.Open(TestFonts.Regular);
        var glyphs = TestFonts.Shape(TestFonts.Regular, text, UnitsPerCap).Artwork.Glyphs;
        var bearing = LeftEdge(font, text[1]) - LeftEdge(font, text[0]);
        Assert.Equal(units + bearing, glyphs[1].Shape.MinX - glyphs[0].Shape.MinX, 2);
    }

    [Fact]
    public void Shape_AddsLetterSpacingAndLeavesRoomForSpaces()
    {
        var tight = Edges(new SignLine { Text = "H H" });
        var loose = Edges(new SignLine { Text = "H H", LetterSpacingMm = 10 });
        Assert.Equal(20, loose[1] - tight[1], 3);
        // H is 1540 wide and the space 651, at 300 mm for 1493 units.
        Assert.Equal((1540 + 651) * 300 / UnitsPerCap, tight[1], 2);

        static double[] Edges(SignLine line) => new TextShaper()
            .Shape([line with { Font = TestFonts.Choice(TestFonts.Regular), CapHeightMm = 300 }])
            .Artwork.Glyphs.Select(glyph => glyph.Shape.MinX).ToArray();
    }

    [Theory]
    [InlineData(TextAlign.Left, 0)]
    [InlineData(TextAlign.Center, 0.5)]
    [InlineData(TextAlign.Right, 1)]
    public void Shape_StacksAndAlignsLinesByTheirRealEdges(TextAlign align, double share)
    {
        var font = TestFonts.Choice(TestFonts.Regular);
        var artwork = new TextShaper().Shape(
        [
            new SignLine { Text = "HIỆP HÒA", Font = font, CapHeightMm = 300, GapBelowMm = 80, Align = align },
            new SignLine { Text = "  ", Font = null },
            new SignLine { Text = "HTH", Font = font, CapHeightMm = 120, Align = align },
        ]).Artwork;
        Assert.Equal(new[] { 0, 2 }, artwork.Glyphs.Select(glyph => glyph.Line).Distinct().ToArray());
        var top = artwork.Glyphs.Where(glyph => glyph.Line == 0).ToList();
        var bottom = artwork.Glyphs.Where(glyph => glyph.Line == 2).ToList();
        Assert.Equal(0, bottom[0].Shape.MinY, 3);
        Assert.Equal(120 + 80, top[0].Shape.MinY, 2);
        Assert.Equal(0, top.Min(glyph => glyph.Shape.MinX), 3);
        var (left, right) = (bottom.Min(glyph => glyph.Shape.MinX), bottom.Max(glyph => glyph.Shape.MaxX));
        Assert.Equal((artwork.WidthMm - (right - left)) * share, left, 2);
    }

    [Fact]
    public void Shape_ListsMissingLettersAndDrawsNoBoxes()
    {
        var result = TestFonts.Shape(TestFonts.Regular, "Ăn 漢 cơm 漢字 \U000F0000");
        Assert.Equal("Ăncơm", string.Concat(result.Artwork.Glyphs.Select(glyph => glyph.Text)));
        var notice = Assert.Single(result.Notices);
        Assert.Equal(NoticeLevel.Problem, notice.Level);
        Assert.StartsWith("Dòng 1: font DejaVu Sans không có 漢, 字, ", notice.Text);
    }

    [Fact]
    public void Shape_ReportsLinesItCannotWrite()
    {
        var font = TestFonts.Choice(TestFonts.Regular);
        var result = new TextShaper().Shape(
        [
            new SignLine { Text = "A" },
            new SignLine { Text = "B", Font = font, CapHeightMm = 0 },
            new SignLine { Text = "C", Font = font, CapHeightMm = double.NaN },
            new SignLine { Text = "D", Font = TestFonts.Choice(Path.Combine(TestFonts.Folder, "mat.ttf")) },
            new SignLine { Text = "E", Font = font },
        ]);
        Assert.Equal("E", Assert.Single(result.Artwork.Glyphs).Text);
        var expected = new[]
        {
            "Dòng 1: chưa chọn font.",
            "Dòng 2: chiều cao chữ phải lớn hơn 0 mm.",
            "Dòng 3: chiều cao chữ phải lớn hơn 0 mm.",
            "Dòng 4: không mở được file font mat.ttf. Xem file còn đó không, hoặc chọn font khác.",
        };
        Assert.Equal(expected, result.Notices.Select(notice => notice.Text));
    }

    [Fact]
    public void Shape_TakesAccentsTypedApart()
    {
        var typedApart = TestFonts.Shape(TestFonts.Regular, "Tie\u0302\u0301ng Vie\u0323\u0302t");
        var ready = TestFonts.Shape(TestFonts.Regular, "Tiếng Việt");
        Assert.Equal("TiếngViệt", string.Concat(typedApart.Artwork.Glyphs.Select(glyph => glyph.Text)));
        Assert.Equal(ready.Artwork.Outline.Area, typedApart.Artwork.Outline.Area, 3);
    }

    // No font has these ready. HarfBuzz and FreeType draw them this high and low, in units of 1/2048 em.
    [Theory]
    [InlineData("x\u0301", 1638, 0)]
    [InlineData("x\u0323", 1120, -374)]
    public void Shape_PutsACombiningMarkOnItsLetter(string letter, double top, double bottom)
    {
        var result = TestFonts.Shape(TestFonts.Regular, letter, UnitsPerCap);
        Assert.Empty(result.Notices);
        var shape = Assert.Single(result.Artwork.Glyphs).Shape;
        Assert.InRange(shape.Height, top - bottom - 1.5, top - bottom + 1.5);
        var pieces = shape.Pieces().OrderBy(piece => piece.Area).ToList();
        Assert.Equal(2, pieces.Count);
        // Within the letter's width: an acute leans, so its middle is not over the letter's.
        Assert.InRange(pieces[0].MinX, pieces[1].MinX, pieces[1].MaxX);
        Assert.InRange(pieces[0].MaxX, pieces[1].MinX, pieces[1].MaxX);
    }

    [Fact]
    public void Shape_BuildsALetterFromItsMarksWhenTheFontLacksIt()
    {
        var builder = new TestFontBuilder();
        builder.Map('e', builder.AddGlyph(TestFontBuilder.Rectangle(0, 0, 300, 500), 400));
        builder.Map(0x302, builder.AddGlyph(TestFontBuilder.Rectangle(-200, 0, 100, 60), 0));
        builder.Map(0x301, builder.AddGlyph(TestFontBuilder.Rectangle(-90, 0, 40, 50), 0));
        builder.Map(0x323, builder.AddGlyph(TestFontBuilder.Rectangle(-80, 0, 30, 30), 0));
        var folder = Directory.CreateTempSubdirectory("shop-fonts").FullName;
        try
        {
            var path = builder.Save(folder, "marks.ttf");
            // A gap of 56 (8% of a capital) between parts: letter, circumflex, accent, each centered.
            var high = TestFonts.Shape(path, "ế", TestFontBuilder.CapHeight).Artwork.Glyphs.Single().Shape.Pieces();
            Assert.Equal(3, high.Count);
            Assert.All(high, piece => Assert.Equal(150, (piece.MinX + piece.MaxX) / 2, 3));
            Assert.Equal(new[] { 0.0, 556, 672 }, high.Select(piece => Math.Round(piece.MinY, 3)).Order().ToArray());
            var low = TestFonts.Shape(path, "ẹ", TestFontBuilder.CapHeight).Artwork.Glyphs.Single().Shape;
            Assert.Equal(500 + 56 + 30, low.Height, 3);
            Assert.Contains("không có ơ", TestFonts.Shape(path, "eơ").Notices.Single().Text);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Shape_GivesTheCurvesInTheSamePlace()
    {
        var result = TestFonts.Shape(TestFonts.Regular, "Phở Ổ", 400);
        Assert.Equal(result.Artwork.Glyphs.Count, result.Curves.Count);
        foreach (var (glyph, curves) in result.Artwork.Glyphs.Zip(result.Curves))
        {
            var redrawn = curves.ToRegion();
            Assert.InRange(redrawn.Subtract(glyph.Shape).Area + glyph.Shape.Subtract(redrawn).Area, 0, 0.5);
        }
    }

    private static double LeftEdge(FontFile font, char letter) =>
        font.Outline(font.GlyphIndex(letter)).ToRegion().MinX;
}
