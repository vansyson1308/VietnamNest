using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Tests.Pricing;

public class QuoteBuilderTests
{
    [Theory]
    [InlineData(null, 0, 1_234_567)]
    [InlineData(0, 0, 1_234_567)]
    [InlineData(8, 98_765, 1_333_332)]
    [InlineData(10, 123_457, 1_358_024)]
    public void ForSigns_AddsTaxToTheDong(int? vat, long tax, long total)
    {
        var prices = new PriceBook { VatPercent = vat };
        var quote = QuoteBuilder.ForSigns([], [QuoteBuilder.Extra("Việc", 1_234_567)], prices);
        Assert.Equal(tax, quote.VatVnd);
        Assert.Equal(total, quote.TotalVnd);
    }

    [Fact]
    public void ForSigns_RoundsHalfADongUp()
    {
        var line = new QuoteLine { Description = "Việc", Quantity = 0.5, UnitPriceVnd = 1_001 };
        var quote = new Quote { Lines = [line], DiscountPercent = 50 };
        Assert.Equal((501L, 251L, 250L), (quote.SubtotalVnd, quote.DiscountVnd, quote.BeforeTaxVnd));
    }

    [Fact]
    public void ForSigns_DescribesTheSign()
    {
        var build = SignSamples.Build("mica-sang-formex", SignSamples.Letters(("A", 200, 300), ("N", 200, 500)), 2);
        build = build with { Spec = build.Spec with { Name = "QUÁN AN" } };
        var price = SignPricer.Estimate(build, [], SamplePrices.Create(), CustomerKind.Retail).Prices[0];
        var line = QuoteBuilder.ForSigns([new SignOffer(build, price)], [], new PriceBook()).Lines.Single();
        Assert.Equal("Biển “QUÁN AN”, mica-sang-formex, 2 chữ cao 300-500 mm, khung 450 x 500 mm", line.Description);
        // 0.45 x 0.5 m at 2,200,000 each.
        Assert.Equal((2.0, 495_000L, 990_000L), (line.Quantity, line.UnitPriceVnd, line.AmountVnd));
    }

    [Fact]
    public void ForSigns_LeavesAnEmptyQuoteEmpty() =>
        Assert.Equal(0, QuoteBuilder.ForSigns([], [], SamplePrices.Create()).TotalVnd);
}
