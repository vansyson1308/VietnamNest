using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Tests.Orders;

public class QuoteMessageTests
{
    private static readonly Order Cutting = new()
    {
        Id = "1",
        Number = "BG-2701-003",
        Customer = new Customer { Name = "Acme" },
        DueOn = new DateOnly(2027, 1, 20),
        Laser = new LaserJob { Items = [Item("P01", 10), Item("P02", 4)] },
        Quote = new Quote
        {
            Lines = [new QuoteLine { Description = "Cắt", UnitPriceVnd = 1_000_000, CostVnd = 654_321 }],
            DiscountPercent = 5,
            VatPercent = 10,
        },
    };

    [Fact]
    public void For_Tells_Who_What_How_Much_And_When()
    {
        var text = QuoteMessage.For(Cutting, new ShopProfile { Name = "Xưởng Mẫu", Phone = "0900 000 000" },
            new DateOnly(2027, 1, 9));

        Assert.Equal("""
            Xưởng Mẫu gửi báo giá BG-2701-003, khách Acme
            - Cắt 2 loại chi tiết, tổng 14 cái
            Đã trừ chiết khấu 5%.
            Tổng: 1.045.000 đ (đã gồm VAT 10%)
            Hẹn giao: 20/01/2027
            Giá giữ đến hết ngày 09/01/2027
            Liên hệ: 0900 000 000
            """.ReplaceLineEndings("\n"), text);
    }

    [Fact]
    public void For_Never_Shows_What_The_Shop_Pays() =>
        Assert.DoesNotContain("654", QuoteMessage.For(Cutting, new ShopProfile()));

    [Fact]
    public void For_Works_With_Nothing_Filled_In()
    {
        var text = QuoteMessage.For(new Order { Id = "", Number = "" }, new ShopProfile());

        Assert.Equal("Báo giá\nTổng: 0 đ (chưa tách VAT)", text);
    }

    [Fact]
    public void For_Marks_Sample_Prices_As_Provisional() =>
        Assert.Contains("tạm tính", QuoteMessage.For(Cutting with { UsesSamplePrices = true }, new ShopProfile()));

    [Fact]
    public void For_Names_Signs_And_Shortens_A_Long_List()
    {
        var sign = new SignSpec
        {
            Name = "CÀ PHÊ AN",
            Construction = new SignConstruction { Id = "x", Name = "chữ mica sáng mặt" },
            Quantity = 2,
        };

        var one = QuoteMessage.For(new Order { Id = "", Number = "", Signs = [sign] }, new ShopProfile());
        var many = QuoteMessage.For(new Order { Id = "", Number = "", Signs = [.. Enumerable.Repeat(sign, 12)] },
            new ShopProfile());

        var mounted = QuoteMessage.For(new Order
        {
            Id = "",
            Number = "",
            Signs = [sign],
            Quote = new Quote { Lines = [QuoteBuilder.Extra("Lắp đặt tại chỗ", 800_000)] },
        }, new ShopProfile());

        Assert.Contains("\n- Lắp đặt tại chỗ\n", mounted);
        Assert.Contains("- Biển “CÀ PHÊ AN”, chữ mica sáng mặt, 2 bộ", one);
        Assert.Contains("- và 5 mục khác", many);
        Assert.Equal(10, many.Split('\n').Length);
    }

    private static LaserItem Item(string name, int quantity) => new()
    {
        Name = name,
        Shape = Region.Rectangle(0, 0, 100, 50),
        MaterialId = "thep-3",
        Quantity = quantity,
    };
}
