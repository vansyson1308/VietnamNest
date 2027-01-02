using OpenNest.Product.Pages;
using OpenNest.Product.Pages.Signs.Model;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Workflows;

namespace VietnamNest.Shop.UiTests.Signs;

/// <summary>The page's decisions with a real shop behind them, without any window.</summary>
public sealed class SignDeskTests : IDisposable
{
    private static readonly LayoutOptions Quick = new() { TimePerMaterial = TimeSpan.FromSeconds(2) };

    private readonly TestShop shop = new();
    private readonly SignDesk desk;

    public SignDeskTests()
    {
        desk = new SignDesk(shop.Session, TimeSpan.FromMilliseconds(20));
        desk.Start(SignStart.Empty(new SignPreferences(), shop.BoldFont, shop.Session.Prices));
    }

    public void Dispose() => shop.Dispose();

    [Fact]
    public async Task Steps_Follow_Each_Other_From_Typing_To_A_New_Sign()
    {
        Assert.Equal(SignStep.Type, desk.Step);
        await Type("AN");
        Assert.Equal(SignStep.LayOut, desk.Step);
        Assert.True(desk.Quote.TotalVnd > 0);

        await LayOut();
        Assert.Equal(SignStep.SaveAndPrint, desk.Step);
        var order = desk.Save();
        Assert.Equal(SignStep.SaveAndPrint, desk.Step);
        desk.MarkPrinted();
        Assert.Equal(SignStep.Export, desk.Step);
        Assert.Equal(desk.Layout!.Plans.Count, shop.Session.Orders.Load(order.Number).CutPlans.Count);

        var folder = Path.Combine(shop.Session.Folder.Root, "usb");
        var result = desk.Export(shop.Session.DefaultMachines(desk.Layout!, order.Number), folder, false);
        Assert.True(result.Succeeded, string.Join(" ", result.Notices.Select(notice => notice.Text)));
        Assert.Equal(SignStep.MarkCut, desk.Step);
        Assert.Equal(OrderStatus.InProduction, desk.Order!.Status);

        desk.MarkCut(desk.Layout!.Offcuts);
        Assert.Equal(SignStep.StartNew, desk.Step);
        Assert.Equal(OrderStatus.Cut, shop.Session.Orders.Load(order.Number).Status);
        desk.UndoCut();
        Assert.Equal(SignStep.MarkCut, desk.Step);
    }

    [Fact]
    public async Task First_Typed_Letter_Shows_Neither_A_Wrong_Sum_Nor_The_Trouble_Of_An_Empty_Sign()
    {
        desk.Edit(input => input with { Extras = [new ExtraItem("Lắp đặt", 800_000, 500_000)] });
        await desk.Settled;
        desk.Edit(input => input.WithLine(0, line => line with { Text = "AN" }));
        Assert.True(desk.IsWorking);
        Assert.Empty(desk.Notices);
        Assert.Empty(desk.Quote.Lines);
        await desk.Settled;
        Assert.True(desk.Quote.TotalVnd > 800_000);
    }

    [Fact]
    public async Task Signs_In_Two_Colors_Of_One_Sheet_Get_Sheets_Of_Their_Own()
    {
        var preferences = new SignPreferences { ConstructionId = "cat-phang" };
        desk.Start(SignStart.Empty(preferences, shop.BoldFont, shop.Session.Prices));
        await Type("AN");
        Assert.Equal("đỏ", desk.Input.Item.Spec.FaceColor);
        desk.Edit(input => input.Duplicate());
        await desk.Settled;
        await LayOut();
        Assert.Equal("đỏ", Assert.Single(desk.Layout!.Plans).Color);
        desk.Edit(input => input.WithSpec(spec => spec with { FaceColor = "xanh dương" }));
        await desk.Settled;
        await LayOut();
        Assert.Equal(["xanh dương", "đỏ"], desk.Layout!.Plans.Select(plan => plan.Color).Order(StringComparer.Ordinal));
        var order = desk.Save();
        Assert.Equal(2, shop.Session.Orders.Load(order.Number).CutPlans.Count);
    }

    [Fact]
    public async Task Editing_A_Sign_Asks_For_New_Sheets_And_Undo_Brings_Them_Back()
    {
        await Type("AN");
        await LayOut();
        var total = desk.Quote.TotalVnd;
        desk.Edit(input => input.WithLine(0, line => line with { CapHeightMm = 400 }));
        await desk.Settled;
        Assert.Null(desk.Layout);
        Assert.NotEqual(total, desk.Quote.TotalVnd);
        desk.Undo();
        await desk.Settled;
        Assert.NotNull(desk.Layout);
        Assert.Equal(total, desk.Quote.TotalVnd);
    }

    [Fact]
    public async Task Customer_Kind_Changes_Prices_And_Keeps_The_Sheets()
    {
        await Type("AN");
        await LayOut();
        var (retail, cost) = (desk.Offers[0].UnitVnd, desk.Cost!.TotalVnd);
        desk.Edit(input => input with { Customer = new Customer { Kind = CustomerKind.Trade } });
        await desk.Settled;
        Assert.NotNull(desk.Layout);
        Assert.True(desk.Offers[0].UnitVnd < retail);
        Assert.Equal(cost, desk.Cost!.TotalVnd);
    }

    [Fact]
    public async Task Own_Price_Discount_And_Tax_Add_Up()
    {
        await Type("AN");
        desk.Edit(input => input.WithItem(input.Item with { Method = PriceMethod.Own, OwnPriceVnd = 2_000_000 }) with
        {
            Extras = [new ExtraItem("Lắp đặt", 500_000)],
            DiscountPercent = 10,
            VatPercent = 8,
        });
        await desk.Settled;
        // (2,000,000 + 500,000) less 10 percent is 2,250,000; with 8 percent tax 2,430,000.
        Assert.Equal(2_430_000, desk.Quote.TotalVnd);
        Assert.Equal("Giá tự đặt", desk.Chosen!.Name);
    }

    [Fact]
    public async Task Saved_Order_Opens_As_It_Was_Even_After_Prices_Changed()
    {
        await Type("AN");
        desk.Edit(input => input.Add(SignStart.NewItem(new SignPreferences(), shop.BoldFont, shop.Session.Prices)));
        desk.Edit(input => input.WithLine(0, line => line with { Text = "PHỞ" }) with
        {
            Customer = new Customer { Name = "Chị Lan" },
            Extras = [new ExtraItem("Khung sắt", 700_000, 400_000)],
        });
        await desk.Settled;
        await LayOut();
        var order = desk.Save();
        var (total, profit) = (desk.Quote.TotalVnd, desk.Quote.ProfitVnd);

        shop.Session.SavePrices(shop.Session.Prices with { RoundToVnd = 50_000, OverheadPercent = 60 });
        var later = new SignDesk(shop.Session, TimeSpan.Zero);
        later.Open(shop.Session.Orders.Load(order.Number));
        await later.Settled;
        Assert.Equal(["AN", "PHỞ"], later.Input.Items.Select(item => item.Title));
        Assert.Equal("Chị Lan", later.Input.Customer.Name);
        Assert.True(later.ShowsSavedQuote);
        Assert.Equal(total, later.Quote.TotalVnd);
        Assert.Equal(profit, later.Quote.ProfitVnd);
        Assert.NotNull(later.Layout);
        Assert.False(later.HasUnsavedWork);
        Assert.Equal(SignStep.Export, later.Step);

        // Another discount leaves the agreed prices of the signs alone.
        later.Edit(input => input with { DiscountPercent = 10 });
        Assert.Equal(order.Quote.Lines.Select(line => line.AmountVnd),
            later.Quote.Lines.Select(line => line.AmountVnd));
        Assert.True(later.HasUnsavedWork);
    }

    [Fact]
    public async Task Changed_Signs_Of_A_Cut_Order_Become_A_New_Order()
    {
        await Type("AN");
        await LayOut();
        var first = desk.Save();
        desk.MarkCut([]);
        desk.Edit(input => input with { Notes = "giao sáng" });
        Assert.Equal(first.Number, desk.Save().Number);
        await Type("ANH");
        var second = desk.Save();
        Assert.NotEqual(first.Number, second.Number);
        Assert.Equal("AN", shop.Session.Orders.Load(first.Number).Signs[0].Lines[0].Text);
        Assert.Equal(OrderStatus.Quoted, second.Status);
    }

    [Fact]
    public async Task Changing_A_Sign_On_The_Machine_Asks_For_New_Files()
    {
        await Type("AN");
        await LayOut();
        var order = desk.Save();
        var folder = Path.Combine(shop.Session.Folder.Root, "usb");
        desk.Export(shop.Session.DefaultMachines(desk.Layout!, order.Number), folder, false);
        Assert.Equal(OrderStatus.InProduction, desk.Order!.Status);

        await Type("ANH");
        await LayOut();
        Assert.Equal(OrderStatus.Accepted, desk.Save().Status);
        desk.MarkPrinted();
        Assert.Equal(SignStep.Export, desk.Step);
    }

    [Fact]
    public async Task Only_The_Last_Text_Typed_Counts()
    {
        foreach (var text in new[] { "C", "CÀ", "CÀ P", "CÀ PHÊ" })
            desk.Edit(input => input.WithLine(0, line => line with { Text = text }), "text0");
        Assert.True(desk.IsWorking);
        await desk.Settled;
        Assert.False(desk.IsWorking);
        Assert.Equal(5, desk.Draft!.Build.Artwork.Glyphs.Count);
        desk.Undo();
        Assert.Equal(SignStep.Type, desk.Step);
    }

    [Fact]
    public async Task Empty_Tabs_Are_Not_Saved()
    {
        await Type("AN");
        desk.Edit(input => input.Add(SignStart.NewItem(new SignPreferences(), shop.BoldFont, shop.Session.Prices)));
        await desk.Settled;
        await LayOut();
        Assert.Single(desk.Save().Signs);
    }

    [Fact]
    public async Task Letter_Text_Tells_Pieces_And_Leds()
    {
        await Type("Ế");
        var text = LetterText.Of(desk.Draft!.Build, 0);
        Assert.StartsWith("Chữ Ế: ", text);
        Assert.Contains("3 mảnh", text);
        Assert.Contains("LED", text);
    }

    [Fact]
    public async Task Save_Holds_The_Offcut_So_The_Next_Order_Leaves_It()
    {
        var piece = shop.Session.Offcuts.Add(ShopSamples.Acrylic, Shapes.Region.Rectangle(0, 0, 1200, 800));
        await Type("AN");
        await LayOut();
        Assert.Contains(desk.Layout!.Plans.SelectMany(plan => plan.Sheets), sheet => sheet.Stock.OffcutId == piece.Id);
        var order = desk.Save();
        Assert.Equal(order.Number, shop.Session.Offcuts.Load().Value.Items.Single().ReservedBy);

        desk.Start(SignStart.Empty(new SignPreferences(), shop.BoldFont, shop.Session.Prices));
        await Type("AN");
        await LayOut();
        Assert.DoesNotContain(desk.Layout!.Plans.SelectMany(plan => plan.Sheets),
            sheet => sheet.Stock.OffcutId == piece.Id);
    }

    private async Task Type(string text)
    {
        desk.Edit(input => input.WithLine(0, line => line with { Text = text }));
        await desk.Settled;
        Assert.Null(desk.Failure);
    }

    private async Task LayOut()
    {
        await desk.LayOutAsync(Quick, async work => await work(null, CancellationToken.None));
        Assert.NotNull(desk.Layout);
        Assert.All(desk.Layout.Plans, plan => Assert.True(plan.IsComplete));
    }
}
