using OpenNest.Product.Pages.Signs.Model;
using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.UiTests.Signs;

public sealed class SignModelTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2027, 1, 2, 9, 0, 0, TimeSpan.FromHours(7));
        public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
    }

    [Fact]
    public void Undo_Takes_Back_A_Typed_Word_At_Once()
    {
        var clock = new Clock();
        var history = new InputHistory<string>("", clock);
        foreach (var text in new[] { "P", "PH", "PHO" })
        {
            history.Push(text, "text");
            clock.Now += TimeSpan.FromMilliseconds(200);
        }
        clock.Now += TimeSpan.FromSeconds(5);
        history.Push("PHO BO", "text");

        history.Undo();
        Assert.Equal("PHO", history.Current);
        history.Undo();
        Assert.Equal("", history.Current);
        Assert.False(history.CanUndo);
        history.Redo();
        history.Redo();
        Assert.Equal("PHO BO", history.Current);
    }

    [Fact]
    public void Undo_Keeps_Changes_Of_Two_Boxes_Apart()
    {
        var history = new InputHistory<string>("a", new Clock());
        history.Push("b", "height");
        history.Push("c", "text");
        history.Undo();
        Assert.Equal("b", history.Current);
    }

    [Theory]
    [InlineData("25/01/2027", 2027, 1, 25)]
    [InlineData("25-1-27", 2027, 1, 25)]
    [InlineData("25/1", 2027, 1, 25)]
    [InlineData("1/1", 2028, 1, 1)]
    public void DayText_Reads_Days(string text, int year, int month, int day) =>
        Assert.Equal(new DateOnly(year, month, day), DayText.Parse(text, new DateOnly(2027, 1, 2)));

    [Theory]
    [InlineData("32/1")]
    [InlineData("mai")]
    [InlineData("")]
    public void DayText_Refuses_Other_Text(string text) =>
        Assert.Null(DayText.Parse(text, new DateOnly(2027, 1, 2)));

    [Fact]
    public void Removing_A_Sign_Keeps_The_One_On_Screen()
    {
        var input = Input("A", "B", "C") with { Current = 2 };
        Assert.Equal("C", input.Remove(0).Item.Title);
        Assert.Equal("B", input.Remove(2).Item.Title);
        Assert.Equal("C", input.Duplicate().Item.Title);
        Assert.Equal(4, input.Duplicate().Items.Select(item => item.Key).Distinct().Count());
        Assert.Single(Input("A").Remove(0).Items);
    }

    [Fact]
    public void Default_Font_Writes_Vietnamese_And_Is_Bold()
    {
        InstalledFont[] fonts =
        [
            Font("Aaa", "Bold", VietnameseSupport.None, 700),
            Font("Arial", "Regular", VietnameseSupport.FullUnicode, 400),
            Font("Arial", "Bold", VietnameseSupport.FullUnicode, 700),
            Font("Zzz", "Black", VietnameseSupport.FullUnicode, 900),
        ];
        Assert.Equal("Arial Bold", FontCatalog.NameOf(FontCatalog.Default(fonts)!));
        Assert.Equal("Arial", FontCatalog.NameOf(fonts[1]));
        Assert.Equal(2, FontCatalog.Find(fonts, "ari", onlyVietnamese: true).Count);
        Assert.Empty(FontCatalog.Find(fonts, "aaa", onlyVietnamese: true));
        Assert.Single(FontCatalog.Find(fonts, "aaa", onlyVietnamese: false));
        Assert.Null(FontCatalog.Default([]));
    }

    [Fact]
    public void Thicker_Sides_Make_Inner_Parts_Smaller()
    {
        var prices = SamplePrices.Create();
        var kind = SignConstructions.Defaults(prices).First(item => item.Id == "mica-sang-nhom");
        var changed = MaterialChoices.WithSides(kind, "thanh-ton-1.0", prices);
        // 1.0 mm instead of 0.6 mm on every side.
        Assert.Equal(kind.Layers[0].OffsetMm - 0.4, changed.Layers[0].OffsetMm, 6);
        Assert.Equal("thanh-ton-1.0", changed.ReturnMaterialId);
    }

    [Fact]
    public void Every_Kind_Offers_Its_Own_Materials()
    {
        var prices = SamplePrices.Create();
        foreach (var kind in SignConstructions.Defaults(prices))
        {
            foreach (var layer in kind.Layers)
            {
                var offered = MaterialChoices.For(kind, layer, prices);
                Assert.Contains(offered, material => material.Id == layer.MaterialId);
                Assert.True(offered.Count > 3, $"{kind.Id} {layer.Role}: {offered.Count}");
            }
        }
    }

    [Fact]
    public void Hidden_Cost_Leaves_No_Trace_On_The_Price_Cards()
    {
        var offer = new SellingPrice
        {
            Method = PriceMethod.CostPlusMargin,
            Name = "Theo giá vốn cộng lãi",
            Explanation = "Giá vốn 1.000.000 đ, lãi 30% trên giá bán",
            UnitVnd = 1_430_000,
            CostVnd = 1_000_000,
        };
        var other = offer with { Method = PriceMethod.Letter, Name = "Theo chữ", Explanation = "10 chữ" };
        var open = PriceCards.Of([other, offer], other, hidesCost: false);
        Assert.Contains("Lãi", open[0].Verdict);
        Assert.Equal(2, open.Count);

        var hidden = PriceCards.Of([other, offer], other, hidesCost: true);
        Assert.Single(hidden);
        var chosen = PriceCards.Of([other, offer], offer, hidesCost: true);
        foreach (var text in hidden.Concat(chosen)
            .SelectMany(card => new[] { card.Title, card.Verdict, card.Explanation }))
        {
            Assert.DoesNotContain("vốn", text);
            Assert.DoesNotContain("ãi", text);
        }
        var quote = new Quote { Lines = [QuoteBuilder.Extra("Lắp đặt", 500_000, 200_000)] };
        Assert.Equal("", PriceCards.ProfitOf(quote, hidesCost: true));
        Assert.Equal("Cả đơn lãi 300.000 đ (60%)", PriceCards.ProfitOf(quote, hidesCost: false));
    }

    [Fact]
    public void Order_Comes_Back_With_Agreed_Prices_And_Extras()
    {
        var order = new Order
        {
            Id = "1",
            Number = "BG-2701-001",
            Signs = Input("A", "B").Specs,
            Quote = new Quote
            {
                DiscountPercent = 5,
                VatPercent = 8,
                Lines =
                [
                    new QuoteLine { Description = "Biển A", Unit = QuoteBuilder.SignUnit, UnitPriceVnd = 111_000 },
                    new QuoteLine { Description = "Biển B", Unit = QuoteBuilder.SignUnit, UnitPriceVnd = 222_000 },
                    QuoteBuilder.Extra("Lắp đặt", 50_000, 20_000),
                ],
            },
        };
        var input = SignStart.From(order);
        Assert.Equal([111_000, 222_000], input.Items.Select(item => item.OwnPriceVnd));
        Assert.Equal(new ExtraItem("Lắp đặt", 50_000, 20_000), Assert.Single(input.Extras));
        Assert.Equal(5, input.DiscountPercent);
        Assert.Equal(8, input.VatPercent);
    }

    [Fact]
    public void Autosave_Brings_Back_Signs_And_Survives_A_Broken_File()
    {
        using var shop = new TestShop();
        var autosave = new SignAutosave(shop.Session.Folder);
        Assert.Null(autosave.Find());
        var input = Input("CÀ PHÊ AN") with
        {
            Extras = [new ExtraItem("Lắp đặt", 1)],
            DueOn = new DateOnly(2027, 2, 1),
        };
        Assert.True(autosave.Keep(input, "BG-2701-003", new DateTime(2027, 1, 2, 10, 32, 0)));

        var found = new SignAutosave(shop.Session.Folder).Find()!;
        Assert.Equal("CÀ PHÊ AN", found.Input.Item.Title);
        Assert.Equal(input.Item.Spec.Construction.Layers, found.Input.Item.Spec.Construction.Layers);
        Assert.Equal(input.DueOn, found.Input.DueOn);
        Assert.Equal("BG-2701-003", found.OrderNumber);

        foreach (var file in Directory.GetFiles(shop.Session.Folder.Root, "nhap*"))
            File.WriteAllText(file, "{ hỏng");
        Assert.Null(autosave.Find());
        autosave.Forget();
        Assert.Empty(Directory.GetFiles(shop.Session.Folder.Root, "nhap*"));
    }

    [Fact]
    public void Customers_Of_Earlier_Orders_Are_Suggested_Without_Marks()
    {
        using var shop = new TestShop();
        var lan = new Customer { Name = "Chị Lan", Phone = "0912 345 678", Address = "12 phố Huế" };
        var order = new Order { Id = "", Number = "", Customer = lan };
        shop.Session.Orders.Create(order);
        shop.Session.Orders.Create(order with { Customer = lan with { Address = "30 Bạch Mai" } });
        shop.Session.Orders.Create(order with { Customer = new Customer { Name = "Anh Minh" } });
        var book = new CustomerBook(shop.Session.Orders);
        book.Refresh();

        var found = Assert.Single(book.Find("chi lan"));
        Assert.Equal("30 Bạch Mai", book.Recall(found)!.Address);
        Assert.Single(book.Find("345678"));
        Assert.Equal(2, book.Find("").Count);
        Assert.Empty(book.Find("hùng"));
    }

    private static SignInput Input(params string[] texts) => new()
    {
        Items = texts.Select(text => new SignItem
        {
            Spec = new SignSpec
            {
                Construction = SignConstructions.Defaults()[0],
                Lines = [new SignLine { Text = text }],
            },
        }).ToList(),
    };

    private static InstalledFont Font(string family, string style, VietnameseSupport support, int weight) =>
        new(family, style, $"{family}-{style}.ttf", 0, support, weight, false);
}
