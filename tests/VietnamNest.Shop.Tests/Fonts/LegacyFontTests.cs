using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Tests.Fonts;

/// <summary>The old one-byte Vietnamese fonts many sign shops still have.</summary>
public sealed class LegacyFontTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("shop-fonts").FullName;

    public void Dispose() => Directory.Delete(folder, true);

    // Known texts in the old encodings, as they look when opened with a Unicode font.
    [Theory]
    [InlineData("Tôi đi học", "Toâi ñi hoïc")]
    [InlineData("Việt Nam", "Vieät Nam")]
    [InlineData("Đường phố", "Ñöôøng phoá")]
    [InlineData("Cộng hòa xã hội chủ nghĩa", "Coäng hoøa xaõ hoäi chuû nghóa")]
    [InlineData("ĐỘC LẬP TỰ DO HẠNH PHÚC", "ÑOÄC LAÄP TÖÏ DO HAÏNH PHUÙC")]
    [InlineData("Kỳ Mỹ Tỵ kỷ lý", "Kyø Myõ Tî kyû lyù")]
    public void ToVni_WritesKnownTexts(string text, string expected) =>
        Assert.Equal(expected, string.Concat(text.Select(c => VietnameseLetters.ToVni(c) ?? c.ToString())));

    [Theory]
    [InlineData("Tôi đi học", "T«i ®i häc")]
    [InlineData("Việt Nam", "ViÖt Nam")]
    [InlineData("Đường phố", "§\u00ADêng phè")]
    [InlineData("Cộng hòa xã hội chủ nghĩa", "Céng hßa x· héi chñ nghÜa")]
    public void ToTcvn3_WritesKnownTexts(string text, string expected) =>
        Assert.Equal(expected, string.Concat(text.Select(c => VietnameseLetters.ToTcvn3(c) ?? c)));

    [Fact]
    public void Tables_GiveEveryLetterItsOwnCode()
    {
        Assert.Equal(134, VietnameseLetters.All.Distinct().Count());
        Assert.Equal(VietnameseLetters.Upper, VietnameseLetters.Lower.ToUpperInvariant());
        Assert.Equal(134, VietnameseLetters.All.Select(VietnameseLetters.ToVni).Distinct().Count());
        var oneByte = VietnameseLetters.All.Select(VietnameseLetters.ToTcvn3).Where(c => c is not null).ToList();
        Assert.Equal((67 + 7, 67 + 7), (oneByte.Count, oneByte.Distinct().Count()));
        Assert.Null(VietnameseLetters.ToVni('a'));
        Assert.Null(VietnameseLetters.ToTcvn3('Ế'));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Shape_WithAVniFont_PutsTheAccentCharacterAfterItsLetter(int encoding)
    {
        var path = OldFont("VNI-Acme", encoding).Save(folder, "vni.ttf");
        Assert.Equal(VietnameseSupport.Vni, FontFile.Open(path).Vietnamese);
        var result = TestFonts.Shape(path, "ếH", TestFontBuilder.CapHeight);
        Assert.Empty(result.Notices);
        Assert.Equal("ế|H", string.Join("|", result.Artwork.Glyphs.Select(glyph => glyph.Text)));
        // Blocks are as wide as their character code: "e" and then "á", one advance of 300 apart.
        var pieces = result.Artwork.Glyphs[0].Shape.Pieces();
        Assert.Equal("eá", string.Concat(pieces.Select(piece => (char)Math.Round(piece.Width))));
        Assert.Equal(300, pieces[1].MinX - pieces[0].MinX, 3);
        Assert.Equal(600, result.Artwork.Glyphs[1].Shape.MinX, 3);
    }

    [Fact]
    public void Shape_WithATcvn3Font_TakesAccentedCapitalsFromItsCompanion()
    {
        var path = OldFont(".VnAcme", 1).Save(folder, "vnacme.ttf");
        Assert.Equal(VietnameseSupport.Tcvn3, FontFile.Open(path).Vietnamese);
        var font = TestFonts.Choice(path);
        var line = new SignLine { Text = "ếÊẾ", Font = font, CapHeightMm = TestFontBuilder.CapHeight };

        var alone = new TextShaper(new InstalledFonts(folder, [])).Shape([line]);
        Assert.Equal(new[] { 0xD5, 0xA3 }, Widths(alone));
        Assert.Equal("Dòng 1: font .VnAcme không có Ế. Chữ hoa có dấu nằm trong font .VnAcmeH: "
            + "cài thêm font đó hoặc chọn font Unicode.", alone.Notices.Single().Text);

        OldFont(".VnAcmeH", 1).Save(folder, "vnacmeh.ttf");
        var together = new TextShaper(new InstalledFonts(folder, [])).Shape([line]);
        Assert.Empty(together.Notices);
        Assert.Equal(new[] { 0xD5, 0xA3, 0xD5 }, Widths(together));
    }

    [Fact]
    public void Shape_WithATcvn3CapitalFont_TakesSmallAndCapitalLettersAlike()
    {
        var path = OldFont(".VnAcmeH", 1).Save(folder, "vnacmeh.ttf");
        Assert.Equal(new[] { 0xD5, 0xD5 }, Widths(TestFonts.Shape(path, "ếẾ", TestFontBuilder.CapHeight)));
    }

    [Fact]
    public void Shape_WithAnOldFont_DoesNotShowAnotherLetterForAForeignOne()
    {
        var path = OldFont("VNI-Acme", 1).Save(folder, "vni.ttf");
        var result = TestFonts.Shape(path, "Hñ");
        Assert.Single(result.Artwork.Glyphs);
        Assert.Contains("không có ñ", result.Notices.Single().Text);
    }

    private static int[] Widths(ShapedText text) =>
        text.Artwork.Glyphs.Select(glyph => (int)Math.Round(glyph.Shape.Width)).ToArray();

    /// <summary>One block per printable byte, as wide as the byte's value.</summary>
    private static TestFontBuilder OldFont(string family, int encoding)
    {
        var builder = new TestFontBuilder { Family = family, MapEncoding = encoding };
        var page = encoding == 0 ? 0xF000 : 0;
        for (var code = 0x21; code <= 0xFF; code++)
        {
            if (code is >= 0x7F and <= 0xA0)
                continue;
            var height = code == 'H' ? TestFontBuilder.CapHeight : 400;
            builder.Map(page + code, builder.AddGlyph(TestFontBuilder.Rectangle(0, 0, code, height), 300));
        }
        return builder;
    }
}
