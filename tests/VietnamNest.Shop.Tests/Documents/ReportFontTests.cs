using System.Buffers.Binary;
using System.Text;
using OpenNest.Reporting;
using VietnamNest.Shop.Documents;
using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Tests.Fonts;

namespace VietnamNest.Shop.Tests.Documents;

public class ReportFontTests
{
    public static TheoryData<string> Fonts => new() { TestFonts.Regular, TestFonts.Bold };

    /// <summary>PDFsharp leaves out the accents of a letter built from an accented letter, such as "ệ".</summary>
    [Fact]
    public void WriteQuote_EmbedsEveryPartOfEveryVietnameseLetter()
    {
        var file = Path.Combine(Path.GetTempPath(), $"vietnamnest-{Guid.NewGuid():N}.pdf");
        try
        {
            var order = new Order
            {
                Id = "",
                Number = "1",
                Customer = new Customer { Name = VietnameseLetters.All },
            };
            ShopDocuments.WriteQuote(order, new ShopProfile { Name = VietnameseLetters.All }, [], file);
            var fonts = PdfProbe.EmbeddedFonts(file);
            Assert.Equal(2, fonts.Count);
            Assert.All(fonts, font => Assert.Empty(PartsWithoutShape(font)));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Theory]
    [MemberData(nameof(Fonts))]
    public void Flatten_DrawsEveryLetterAsBefore(string path)
    {
        var original = File.ReadAllBytes(path);
        var flat = FlatGlyphFont.Flatten(original);
        Assert.NotEqual(original, flat);
        var (before, after) = (FontFile.Read(new MemoryStream(original)), FontFile.Read(new MemoryStream(flat)));
        Assert.Equal(before.GlyphCount, after.GlyphCount);
        for (var glyph = 0; glyph < before.GlyphCount; glyph++)
        {
            Assert.Equal(before.Advance(glyph), after.Advance(glyph));
            Assert.Equal(before.Outline(glyph).Contours.SelectMany(contour => contour),
                after.Outline(glyph).Contours.SelectMany(contour => contour));
        }
        Assert.Equal(flat, FlatGlyphFont.Flatten(flat));
    }

    /// <summary>Glyphs whose parts the font names but does not hold.</summary>
    private static List<int> PartsWithoutShape(byte[] font)
    {
        var tables = Enumerable.Range(0, U16(font, 4)).Select(i => 12 + 16 * i)
            .ToDictionary(at => Encoding.ASCII.GetString(font, at, 4), at => (int)U32(font, at + 8));
        var isLong = U16(font, tables["head"] + 50) != 0;
        var glyphs = U16(font, tables["maxp"] + 4);
        return Enumerable.Range(0, glyphs).Where(glyph => LengthOf(glyph) > 0)
            .SelectMany(glyph => PartsOf(tables["glyf"] + PlaceOf(glyph))).Where(part => LengthOf(part) == 0).ToList();

        int LengthOf(int glyph) => PlaceOf(glyph + 1) - PlaceOf(glyph);
        int PlaceOf(int glyph) => isLong
            ? (int)U32(font, tables["loca"] + 4 * glyph)
            : 2 * U16(font, tables["loca"] + 2 * glyph);

        IEnumerable<int> PartsOf(int at)
        {
            if ((short)U16(font, at) >= 0)
                yield break;
            int flags;
            at += 10;
            do
            {
                flags = U16(font, at);
                yield return U16(font, at + 2);
                // Bit 0: places are words. The bundled fonts scale no part.
                at += (flags & 1) != 0 ? 8 : 6;
            }
            while ((flags & 0x20) != 0);
        }
    }

    private static int U16(byte[] data, int at) => BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(at));

    private static uint U32(byte[] data, int at) => BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(at));
}
