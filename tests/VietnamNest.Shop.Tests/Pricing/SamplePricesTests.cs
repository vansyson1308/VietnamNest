using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Tests.Pricing;

public class SamplePricesTests
{
    private static readonly PriceBook Book = SamplePrices.Create();

    [Theory]
    [InlineData("mica-sua-3", 892_000)]
    [InlineData("mica-trong-3", 852_000)]
    [InlineData("mica-mau-2", 673_000)]
    [InlineData("mica-sua-2.8", 835_000)]
    [InlineData("formex-5", 135_000)]
    [InlineData("formex-10", 280_000)]
    [InlineData("alu-3", 950_000)]
    [InlineData("inox-304-0.8", 1_280_000)]
    [InlineData("inox-vang-guong-0.6", 1_930_000)]
    [InlineData("ton-1.0", 539_000)]
    // 1220 x 2440 x 0.6 mm x 7.93 is 14.1636 kg at 70,000; 1250 x 2500 x 3 mm x 7.85 is 73.59375 kg at 15,000.
    [InlineData("inox-304-0.6", 991_453)]
    [InlineData("thep-3", 1_103_906)]
    public void Create_PricesTheSheetsOtherPartsNameById(string id, long price)
    {
        var material = Book.Material(id);
        Assert.NotNull(material);
        Assert.Equal(price, material.PriceOf(material.Sizes[0]));
    }

    [Fact]
    public void Create_WeighsSheetsLikeTheMillTables()
    {
        // Published: 706.5 kg for 10 x 1500 x 6000 steel, 23.6 kg for 1 x 1219 x 2438 stainless 304.
        Assert.Equal(706.5, Book.Material("thep-10")!.WeightKg(1500.0 * 6000), 1);
        Assert.Equal(23.6, Book.Material("inox-304-2b-1")!.WeightKg(1219.0 * 2438), 1);
    }

    [Fact]
    public void Create_IsMarkedAsSample() => Assert.True(Book.IsSample);

    [Fact]
    public void Create_HasEveryIdOnce()
    {
        string[] ids =
        [
            .. Book.Materials.Select(item => item.Id), .. Book.Returns.Select(item => item.Id),
            .. Book.LedModules.Select(item => item.Id), .. Book.PowerSupplies.Select(item => item.Id),
            .. Book.Work.Select(item => item.Id),
        ];
        Assert.Equal(ids.Length, ids.Distinct().Count());
        string[] expected =
        [
            "thanh-formex-5", "thanh-nhom-0.6", "thanh-inox-0.6", "thanh-ton-1.0", "led-7512-0.72", "led-6113-1.2",
            "nguon-12v5a", "nguon-12v10a", "nguon-12v20a", "nguon-12v33a",
        ];
        Assert.Empty(expected.Except(ids));
        Assert.All(Book.Returns.Where(item => item.SheetMaterialId is not null),
            item => Assert.NotNull(Book.Material(item.SheetMaterialId!)));
    }

    [Fact]
    public void Create_PricesEverySheetButFiberboard()
    {
        var missing = Book.Materials.Where(item => item.Sizes.Any(size => item.PriceOf(size) <= 0));
        Assert.All(missing, item => Assert.StartsWith("mdf-", item.Id));
    }

    [Fact]
    public void Create_SellsEveryConstructionToBothGroups()
    {
        string[] constructions =
        [
            "mica-sang-formex", "mica-sang-nhom", "inox-mat-mica", "inox-hat-chan", "ton-khong-den", "mica-formex",
            "alu-khoet", "cat-phang",
        ];
        Assert.Equal(constructions, Book.RetailSigns.Select(item => item.ConstructionId).ToArray());
        Assert.Equal(constructions, Book.TradeSigns.Select(item => item.ConstructionId).ToArray());
        foreach (var (retail, trade) in Book.RetailSigns.Zip(Book.TradeSigns))
        {
            AssertTradeDiscount(retail.PerSquareMeterVnd, trade.PerSquareMeterVnd);
            AssertTradeDiscount(retail.PerCentimeterVnd, trade.PerCentimeterVnd);
            foreach (var (one, other) in retail.PerLetter.Zip(trade.PerLetter))
                AssertTradeDiscount(one.PriceVnd, other.PriceVnd);
        }
    }

    [Fact]
    public void Create_LeavesNoGapBetweenLetterTiers()
    {
        foreach (var prices in Book.RetailSigns)
        {
            foreach (var (lower, upper) in prices.PerLetter.Zip(prices.PerLetter.Skip(1)))
                Assert.Equal(lower.ToMm, upper.FromMm);
        }
    }

    [Fact]
    public void Create_CanCutEveryMaterialItSells()
    {
        var uncut = Book.Materials
            .Where(item => CutRateTable.Find(Book, item.Family, item.ThicknessMm) is null).Select(item => item.Id);
        // Acrylic over 10 mm has no published cutting price.
        string[] expected =
            ["mica-mau-15", "mica-mau-20", "mica-sua-15", "mica-sua-20", "mica-trong-15", "mica-trong-20"];
        Assert.Equal(expected, uncut.Order(StringComparer.Ordinal).ToArray());
    }

    private static void AssertTradeDiscount(long retail, long trade)
    {
        if (retail > 0)
            Assert.InRange((double)trade / retail, 0.6999, 0.7501);
    }
}
