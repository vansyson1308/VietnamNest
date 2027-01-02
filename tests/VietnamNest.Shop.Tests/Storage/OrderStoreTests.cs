using System.Diagnostics;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Storage;

namespace VietnamNest.Shop.Tests.Storage;

[Collection(TimedTests.Name)]
public sealed class OrderStoreTests : IDisposable
{
    private readonly TestFolder folder = new();
    private readonly OrderStore store;

    public OrderStoreTests() => store = new OrderStore(folder.Shop);

    public void Dispose() => folder.Dispose();

    [Fact]
    public void Create_NumbersOrdersWithinTheMonth()
    {
        Assert.Equal("BG-2701-001", store.Create(SampleOrders.Simple()).Number);
        Assert.Equal("BG-2701-002", store.Create(SampleOrders.Simple()).Number);
        folder.Clock.Now = folder.Clock.Now.AddMonths(1);
        Assert.Equal("BG-2702-001", store.Create(SampleOrders.Simple()).Number);
    }

    [Fact]
    public void Create_NeverRepeatsANumberFromTwoWindows()
    {
        var windows = new[] { store, new OrderStore(folder.Open()) };
        var numbers = new string[40];
        Parallel.For(0, numbers.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 },
            i => numbers[i] = windows[i % 2].Create(SampleOrders.Simple($"Khách {i}")).Number);
        Assert.Equal(40, numbers.Distinct().Count());
        Assert.Equal("BG-2701-040", numbers.Max());
        Assert.Equal(40, store.List().Orders.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Create_DoesNotReuseTheNumberOfARemovedOrder(bool loseCounter)
    {
        var order = store.Create(SampleOrders.Simple());
        store.Remove(order.Number);
        if (loseCounter)
            File.WriteAllText(folder.PathOf("don-hang", "so-don.json"), "hỏng");
        Assert.Equal("BG-2701-002", store.Create(SampleOrders.Simple()).Number);
        store.BringBack(order.Number);
        Assert.Equal(2, store.List().Orders.Count);
    }

    [Fact]
    public void Save_KeepsTheVersionBefore()
    {
        var order = store.Create(SampleOrders.Full());
        var saved = store.Save(order with { Notes = "Bản hai" });
        Assert.Equal("Bản hai", store.Load(order.Number).Notes);
        Assert.True(saved.ChangedAt > order.ChangedAt);

        var path = PathOf(order);
        File.WriteAllText(path, File.ReadAllText(path)[..500]);
        Assert.Equal(DataFault.Damaged, FaultOf(() => store.Load(order.Number)));
        Assert.Equal(order.Notes, store.RecoverPrevious(order.Number).Notes);
        Assert.Equal(order.Notes, store.Load(order.Number).Notes);
        Assert.Contains(Directory.GetFiles(folder.PathOf("don-hang")), file => file.Contains(".hong-"));
    }

    [Fact]
    public void Save_RefusesWhenAnotherWindowSavedFirst()
    {
        var order = store.Create(SampleOrders.Simple());
        var other = new OrderStore(folder.Open());
        other.Save(other.Load(order.Number) with { Notes = "Cửa sổ kia" });
        Assert.Equal(DataFault.Conflict, FaultOf(() => store.Save(order with { Notes = "Cửa sổ này" })));
        Assert.Equal("Cửa sổ kia", store.Load(order.Number).Notes);
    }

    [Theory]
    [InlineData("\"Version\":1", "\"Version\":2")]
    [InlineData("\"Notes\":", "\"TruongMoi\":5,\"Notes\":")]
    public void Save_NeverWritesOverAFileFromANewerVersion(string from, string to)
    {
        var order = store.Create(SampleOrders.Simple());
        var newer = File.ReadAllText(PathOf(order)).Replace(from, to);
        File.WriteAllText(PathOf(order), newer);
        Assert.Equal(DataFault.Newer, FaultOf(() => store.Load(order.Number)));
        Assert.Equal(DataFault.Newer, FaultOf(() => store.Save(order)));
        Assert.Equal(newer, File.ReadAllText(PathOf(order)));
    }

    [Fact]
    public void Load_AcceptsAFileNotepadSaved()
    {
        var order = store.Create(SampleOrders.Simple());
        File.WriteAllText(PathOf(order), File.ReadAllText(PathOf(order)), new System.Text.UTF8Encoding(true));
        Assert.Equal(order.Customer.Name, store.Load(order.Number).Customer.Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\0\0\0\0")]
    [InlineData("không phải JSON")]
    [InlineData("null")]
    public void List_ReportsABrokenFileAndKeepsTheRest(string content)
    {
        var (first, second) = (store.Create(SampleOrders.Simple()), store.Create(SampleOrders.Simple("Xưởng Bình")));
        File.WriteAllText(PathOf(first), content);
        var list = store.List();
        Assert.Equal(second.Number, list.Orders.Single().Number);
        Assert.Contains(first.Number, list.Problems.Single().Text);
        Assert.Equal(content, File.ReadAllText(PathOf(first)));
    }

    [Fact]
    public void Find_NarrowsByTextStatusAndDay()
    {
        var cafe = store.Create(SampleOrders.Full());
        folder.Clock.Now = folder.Clock.Now.AddDays(3);
        var shop = store.Create(SampleOrders.Simple("Xưởng Đại Bình", "0987 654 321"));

        Assert.Equal(new[] { shop.Number, cafe.Number }, Numbers(new OrderQuery()));
        Assert.Equal(new[] { cafe.Number }, Numbers(new OrderQuery { Text = "ca phe" }));
        Assert.Equal(new[] { shop.Number }, Numbers(new OrderQuery { Text = "dai binh" }));
        Assert.Equal(new[] { shop.Number }, Numbers(new OrderQuery { Text = "0987654" }));
        Assert.Equal(new[] { shop.Number }, Numbers(new OrderQuery { Text = "2701-002" }));
        Assert.Equal(new[] { cafe.Number }, Numbers(new OrderQuery { Status = OrderStatus.InProduction }));
        Assert.Equal(new[] { cafe.Number }, Numbers(new OrderQuery { To = new DateOnly(2027, 1, 15) }));
        Assert.Equal(new[] { shop.Number }, Numbers(new OrderQuery { From = new DateOnly(2027, 1, 16) }));
        Assert.Empty(Numbers(new OrderQuery { Text = "không có ai" }));

        string[] Numbers(OrderQuery query) => store.Find(query).Orders.Select(order => order.Number).ToArray();
    }

    [Fact]
    public void List_SeesChangesMadeAfterTheIndex()
    {
        var order = store.Create(SampleOrders.Simple());
        store.List();
        new OrderStore(folder.Open()).Save(order with { Status = OrderStatus.Delivered });
        Assert.Equal(OrderStatus.Delivered, store.List().Orders.Single().Status);
    }

    [Fact]
    public void List_OpensFiveThousandOrdersWithinASecond()
    {
        var order = store.Create(SampleOrders.Simple());
        var text = File.ReadAllText(PathOf(order));
        for (var number = 2; number <= 5000; number++)
        {
            var name = $"BG-2701-{number:000}";
            File.WriteAllText(folder.PathOf("don-hang", name + ".json"), text.Replace(order.Number, name));
        }
        Assert.Equal(5000, store.List().Orders.Count);

        var later = new OrderStore(folder.Open());
        var time = Stopwatch.StartNew();
        Assert.Equal(5000, later.List().Orders.Count);
        Assert.True(time.ElapsedMilliseconds < 1000, $"{time.ElapsedMilliseconds} ms");

        time.Restart();
        Assert.Equal("BG-2701-5001", later.Create(SampleOrders.Simple()).Number);
        Assert.Equal(5001, later.List().Orders.Count);
        Assert.True(time.ElapsedMilliseconds < 1500, $"{time.ElapsedMilliseconds} ms after one more");
    }

    /// <summary>
    /// What version 1 wrote before discounts said what they are taken from: 5% of 2,000,001 is 100,000 and VAT 8%
    /// of the rest 152,000. Money agreed must never move.
    /// </summary>
    [Fact]
    public void Load_KeepsTheMoneyOfAnOlderOrder()
    {
        File.WriteAllText(folder.PathOf("don-hang", "BG-2612-007.json"), """
            {"Version":1,"Id":"a","Number":"BG-2612-007","CreatedAt":"2026-12-30T09:00:00",
             "ChangedAt":"2026-12-30T09:00:00","Status":"Accepted","Customer":{"Name":"Anh Bình","Kind":"Trade"},
             "Quote":{"Lines":[{"Description":"Cắt Thép 3 mm","Unit":"m","Quantity":2.5,"UnitPriceVnd":800000,
               "CostVnd":900000},{"Description":"Lẻ","Quantity":1,"UnitPriceVnd":1}],
               "DiscountPercent":5,"VatPercent":8},"UsesSamplePrices":true}
            """);
        var quote = store.Load("BG-2612-007").Quote;
        Assert.Equal((2_000_001L, 100_000L), (quote.SubtotalVnd, quote.DiscountVnd));
        Assert.Equal((152_000L, 2_052_001L), (quote.VatVnd, quote.TotalVnd));
        Assert.Equal("Chiết khấu 5%", QuoteBuilder.DiscountName(quote));
        Assert.Equal(quote.TotalVnd, store.List().Orders.Single().TotalVnd);
    }

    [Theory]
    [InlineData("../xuong")]
    [InlineData("BG-2701-1")]
    [InlineData("")]
    public void Load_RefusesWhatIsNotAnOrderNumber(string number) =>
        Assert.Equal(DataFault.Missing, FaultOf(() => store.Load(number)));

    private string PathOf(Order order) => folder.PathOf("don-hang", order.Number + ".json");

    private static DataFault FaultOf(Action action) => Assert.Throws<ShopDataException>(action).Fault;

    [Fact]
    public void FindRemoved_ListsOnlyOrdersInTheBin()
    {
        Assert.Empty(store.FindRemoved(new OrderQuery()).Orders);
        store.Create(SampleOrders.Simple("Quán Cà Phê An"));
        var second = store.Create(SampleOrders.Simple("Nhà thuốc Đức Tín"));
        store.Remove(second.Number);
        Assert.Equal(second.Number, store.FindRemoved(new OrderQuery()).Orders.Single().Number);
        Assert.Empty(store.FindRemoved(new OrderQuery { Text = "ca phe" }).Orders);
        store.BringBack(second.Number);
        Assert.Empty(store.FindRemoved(new OrderQuery()).Orders);
    }
}
