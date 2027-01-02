using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Tests.Signs;

public class SignConstructionsTests
{
    [Fact]
    public void Defaults_HaveTheIdsPricesAreKeyedBy()
    {
        var kinds = SignConstructions.Defaults();
        Assert.Equal(new[]
        {
            "mica-sang-formex", "mica-sang-nhom", "inox-mat-mica", "inox-hat-chan", "ton-khong-den", "mica-formex",
            "alu-khoet", "cat-phang",
        }, kinds.Select(kind => kind.Id));
        Assert.All(kinds, kind => Assert.EndsWith(".", kind.Description));
        Assert.Single(kinds, kind => kind.IsPanel);
        Assert.All(kinds.SelectMany(kind => kind.Layers), layer =>
            Assert.Contains(SignSamples.Prices.Materials, material => material.Id == layer.MaterialId));
    }

    [Fact]
    public void Defaults_LeavePlayInsideTheWallThePriceBookLists()
    {
        var thick = new PriceBook { Returns = [new() { Id = "thanh-nhom-0.6", Name = "", ThicknessMm = 0.8 }] };
        Assert.Equal(-0.9, FaceOffset(null), 6);
        Assert.Equal(-1.1, FaceOffset(thick), 6);

        static double FaceOffset(PriceBook? prices) => SignConstructions.Defaults(prices)
            .Single(kind => kind.Id == "mica-sang-nhom").Layers.Single(layer => layer.Role == LayerRole.Face).OffsetMm;
    }

    [Fact]
    public void EngravedText_StaysInsideItsBoxAndKnowsEveryCodeCharacter()
    {
        const string text = "ABCDEFGHIJKLMNOPQRSTUVWXYZ-0123456789";
        foreach (var character in text)
            Assert.NotEmpty(EngravedText.Draw(character.ToString(), 0, 0, 6));
        var points = EngravedText.Draw(text, 100, 50, 6).SelectMany(mark => mark.Points).ToList();
        Assert.Equal(EngravedText.WidthOf(text, 6), points.Max(at => at.x) - points.Min(at => at.x), 6);
        Assert.Equal(47, points.Min(at => at.y), 6);
        Assert.Equal(53, points.Max(at => at.y), 6);
    }
}
