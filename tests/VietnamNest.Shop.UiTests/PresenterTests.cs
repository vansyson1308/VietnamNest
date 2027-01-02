using OpenNest.Product;
using OpenNest.Product.Pages;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Storage;
using Region = VietnamNest.Shop.Shapes.Region;

namespace VietnamNest.Shop.UiTests;

public sealed class PresenterTests : IDisposable
{
    private readonly TestShop shop = new();

    public void Dispose() => shop.Dispose();

    [Fact]
    public void HomeNews_Lists_What_Is_Due_Late_First()
    {
        ShopSamples.Fill(shop.Session);
        var news = HomeNews.Read(shop.Session, ShopSamples.Today);
        Assert.Equal(new[] { -1, 0, 1, 2 }, news.Due.Select(due => due.DaysLeft).ToArray());
        Assert.False(news.NeedsProfile);
        Assert.True(news.HasSamplePrices);
        Assert.Equal(8, news.Orders.Count);
        Assert.Equal(5, news.Offcuts.Count);
        Assert.Equal(news.Offcuts.Max(piece => piece.ValueVnd), news.Offcuts[0].ValueVnd);
        Assert.Empty(news.Problems);
    }

    [Fact]
    public void PriceExample_Shows_Every_Amount_That_Makes_The_Total()
    {
        var rows = new PriceExample(shop.Session).ForCutting(shop.Session.Prices);
        var amounts = rows.Select(row => long.Parse(row.Amount.Replace(".", "").Replace(" đ", ""))).ToList();
        Assert.InRange(amounts[^1] - amounts.SkipLast(1).Sum(), -1, 1);
        Assert.Contains(rows, row => row.Text.StartsWith("Chiết khấu"));
    }

    [Theory]
    [InlineData(-3, "Trễ 3 ngày")]
    [InlineData(0, "Hôm nay")]
    [InlineData(1, "Ngày mai")]
    [InlineData(5, "Còn 5 ngày")]
    public void DueText_Says_Days_As_People_Do(int days, string expected)
    {
        var today = new DateOnly(2027, 2, 27);
        Assert.Equal(expected, DueText.Of(today.AddDays(days), today));
    }

    [Fact]
    public void ChangeStatus_Shelves_Leftovers_Once_And_Takes_Them_Back()
    {
        var desk = new OrderDesk(shop.Session);
        var order = ShopSamples.Sign("An", "AN", OrderStatus.InProduction, 1_000_000) with
        {
            CutPlans = [ShopSamples.PlanOnOneSheet()],
        };
        var number = shop.Session.Orders.Create(order).Number;
        Assert.Contains("vào kho", desk.QuestionFor(shop.Session.Orders.Load(number), OrderStatus.Cut));

        desk.ChangeStatus(number, OrderStatus.Cut);
        var shelved = FreePieces();
        Assert.True(shelved > 0);
        Assert.Equal(OrderStatus.Delivered, desk.ChangeStatus(number, OrderStatus.Delivered).Status);
        Assert.Equal(shelved, FreePieces());

        Assert.NotNull(desk.QuestionFor(shop.Session.Orders.Load(number), OrderStatus.Accepted));
        Assert.Equal(OrderStatus.Accepted, desk.ChangeStatus(number, OrderStatus.Accepted).Status);
        Assert.Equal(0, FreePieces());
        Assert.Equal(OrderStatus.Accepted, shop.Session.Orders.Load(number).Status);
    }

    [Fact]
    public void ChangeStatus_Cancelling_Frees_Held_Pieces()
    {
        var number = shop.Session.Orders.Create(ShopSamples.Sign("An", "AN", OrderStatus.Accepted, 1_000_000)).Number;
        var piece = shop.Session.Offcuts.Add(ShopSamples.Acrylic, Region.Rectangle(0, 0, 500, 400));
        shop.Session.Offcuts.Reserve(piece.Id, number);
        new OrderDesk(shop.Session).ChangeStatus(number, OrderStatus.Cancelled);
        Assert.Single(shop.Session.Offcuts.Available(ShopSamples.Acrylic));
    }

    [Fact]
    public void Duplicate_Starts_Over_With_The_Same_Work()
    {
        var order = shop.Session.Orders.Create(ShopSamples.Sign("An", "AN", OrderStatus.Cut, 1_000_000, 3) with
        {
            CutPlans = [ShopSamples.PlanOnOneSheet()],
        });
        var copy = new OrderDesk(shop.Session).Duplicate(order.Number);
        Assert.NotEqual(order.Number, copy.Number);
        Assert.Equal(OrderStatus.Quoted, copy.Status);
        Assert.Empty(copy.CutPlans);
        Assert.Null(copy.DueOn);
        Assert.Equal(order.Quote.TotalVnd, copy.Quote.TotalVnd);
        Assert.Equal("AN", copy.Signs.Single().Lines.Single().Text);
    }

    [Fact]
    public void ShelfList_Shows_Free_And_Used_Pieces_Apart()
    {
        ShopSamples.Fill(shop.Session);
        var shelf = shop.Session.Offcuts.Load().Value;
        var prices = shop.Session.Prices;
        Assert.Equal(6, ShelfList.Pick(shelf, prices, null, "", false).Count);
        Assert.Single(ShelfList.Pick(shelf, prices, null, "", true));
        Assert.Equal(2, ShelfList.Pick(shelf, prices, ShopSamples.Acrylic, "", false).Count);
        Assert.Equal("T-003", ShelfList.Pick(shelf, prices, null, "ke 2 duoi", false).Single().Offcut.Code);
    }

    [Fact]
    public void ShapeOf_Cuts_The_Corner_Of_An_L()
    {
        Assert.Equal(600_000, ShelfList.ShapeOf(1000, 600, false, null, null)!.Area, 3);
        Assert.Equal(480_000, ShelfList.ShapeOf(1000, 600, true, 400, 300)!.Area, 3);
        Assert.Null(ShelfList.ShapeOf(1000, 600, true, 1000, 300));
        Assert.Null(ShelfList.ShapeOf(1000, null, false, null, null));
    }

    [Theory]
    [InlineData("Quote")]
    [InlineData("ProductionTicket")]
    [InlineData("CuttingSheets")]
    [InlineData("DeliveryNote")]
    public void OrderPrints_Write_Every_Paper(string name)
    {
        var kind = Enum.Parse<PrintKind>(name);
        var order = shop.Session.Orders.Create(ShopSamples.Sign("An", "AN", OrderStatus.Cut, 1_000_000) with
        {
            CutPlans = [ShopSamples.PlanOnOneSheet()],
        });
        Assert.Null(OrderPrints.WhyNot(kind, order));
        var prints = new OrderPrints(shop.Session);
        var path = prints.Write(kind, order);
        Assert.True(new FileInfo(path).Length > 1000);
        Assert.Contains(order.Number, Path.GetFileName(path));

        using var reader = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var second = prints.Write(kind, order);
        Assert.NotEqual(path, second);
        Assert.True(File.Exists(second));
    }

    private int FreePieces() =>
        shop.Session.Offcuts.Load().Value.Items.Count(item => item.UsedAt is null);
}
