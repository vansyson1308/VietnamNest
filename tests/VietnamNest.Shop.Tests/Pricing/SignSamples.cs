using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Tests.Pricing;

/// <summary>Made-up signs whose letters are plain blocks, so every area and length can be checked by hand.</summary>
internal static class SignSamples
{
    public const string LitAcrylic = "mica-sang-formex";

    public static SignBuild Build(string construction, IReadOnlyList<SignGlyph> glyphs, int quantity = 1) => new()
    {
        Spec = new SignSpec
        {
            Construction = new SignConstruction { Id = construction, Name = construction },
            Quantity = quantity,
        },
        Artwork = new SignArtwork(glyphs),
        ReturnDepthMm = 50,
    };

    /// <summary>Blocks side by side, each as wide as asked and 50 mm apart.</summary>
    public static IReadOnlyList<SignGlyph> Letters(params (string Text, double Width, double Height)[] letters)
    {
        var glyphs = new List<SignGlyph>();
        var x = 0.0;
        foreach (var (text, width, height) in letters)
        {
            glyphs.Add(new SignGlyph
            {
                Text = text,
                Shape = Region.Rectangle(x, 0, width, height),
                HeightMm = height,
            });
            x += width + 50;
        }
        return glyphs;
    }

    public static CutPart Part(string material, double width, double height, int quantity = 1) => new()
    {
        Id = $"{material}-{width}-{height}",
        Name = "Mặt chữ",
        Shape = Region.Rectangle(0, 0, width, height),
        MaterialId = material,
        Quantity = quantity,
    };

    public static CutPlan WholeSheetPlan(string material, int sheets, long price, CutPart part)
    {
        var stock = new SheetStock
        {
            Id = material,
            Name = "Tấm",
            MaterialId = material,
            LengthMm = 2440,
            WidthMm = 1220,
            PriceVnd = price,
        };
        var cut = Enumerable.Range(1, sheets)
            .Select(number => new CutSheet(number, stock, [new PlacedPart(part, 10, 10, 0)]));
        return new CutPlan(material, cut.ToList(), []);
    }
}
