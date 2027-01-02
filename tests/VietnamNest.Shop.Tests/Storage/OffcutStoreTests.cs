using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Storage;

namespace VietnamNest.Shop.Tests.Storage;

public sealed class OffcutStoreTests : IDisposable
{
    private const string Material = "mica-sua-3";
    private const string First = "BG-2701-001";
    private const string Second = "BG-2701-002";

    private static readonly PriceBook Prices = SamplePrices.Create();

    private readonly TestFolder folder = new();
    private readonly OffcutStore store;

    public OffcutStoreTests() => store = new OffcutStore(folder.Shop);

    public void Dispose() => folder.Dispose();

    [Fact]
    public void Add_CountsCodesUpAcrossWindows()
    {
        var other = new OffcutStore(folder.Open());
        Parallel.For(0, 20, i => (i % 2 == 0 ? store : other).Add(Material, Region.Rectangle(5, 5, 300 + i, 200)));
        var codes = store.Load().Value.Items.Select(item => item.Code).Order().ToArray();
        Assert.Equal(Enumerable.Range(1, 20).Select(number => $"T-{number:000}").ToArray(), codes);
        Assert.Equal(0, store.Load().Value.Items[0].Shape.MinX);
    }

    [Fact]
    public void Reserve_KeepsTwoOrdersOffOnePiece()
    {
        var item = store.Add(Material, Region.Rectangle(0, 0, 500, 400));
        store.Reserve(item.Id, First);
        Assert.Contains(First, Assert.Throws<ShopDataException>(() => store.Reserve(item.Id, Second)).Message);
        Assert.Empty(store.Available(Material));
        Assert.Empty(store.Available(Material, Second));
        Assert.Single(store.Available(Material, First));
        store.ReleaseAll(First);
        store.Reserve(item.Id, Second);
        Assert.Single(store.Available(Material, Second));
        Assert.Empty(store.Available("formex-5", Second));
    }

    [Fact]
    public void HoldOnly_Follows_The_Sheets_An_Order_Is_Laid_Out_On()
    {
        var (first, second) = (Piece(), Piece());
        store.HoldOnly([first.Id], First);
        Assert.Equal(new[] { second.Id }, store.Available(Material).Select(item => item.Id).ToArray());
        Assert.Throws<ShopDataException>(() => store.HoldOnly([first.Id], Second));
        store.HoldOnly([second.Id], First);
        Assert.Equal(new[] { first.Id }, store.Available(Material).Select(item => item.Id).ToArray());
        store.MarkCut(First, OrderOn(First, second).CutPlans, []);
        store.HoldOnly([], First);
        Assert.NotNull(store.Load().Value.Items.Single(item => item.Id == second.Id).UsedAt);

        Offcut Piece() => store.Add(Material, Region.Rectangle(0, 0, 500, 400));
    }

    private static Order OrderOn(string number, params Offcut[] pieces) => new()
    {
        Id = number,
        Number = number,
        CutPlans = [new CutPlan(Material,
            pieces.Select((piece, i) => new CutSheet(i + 1, OffcutStore.ToStock(piece, Prices), [])).ToList(), [])],
    };

    [Fact]
    public void MarkCut_UsesTheOffcutAndShelvesTheRest()
    {
        var item = store.Add(Material, Region.Rectangle(0, 0, 1000, 600));
        var added = CutOn(item, First);
        Assert.Equal("T-002", added.Single().Code);
        Assert.Equal(First, added.Single().FromOrder);
        Assert.Equal(new[] { "T-002" }, store.Available(Material).Select(offcut => offcut.Code).ToArray());
        Assert.Equal(DataFault.Conflict, Assert.Throws<ShopDataException>(() => CutOn(item, First)).Fault);
        Assert.Equal(DataFault.Conflict, Assert.Throws<ShopDataException>(() => CutOn(item, Second)).Fault);
        Assert.Equal(2, store.Load().Value.Items.Count);
    }

    [Fact]
    public void UndoCut_PutsTheShelfBack()
    {
        var item = store.Add(Material, Region.Rectangle(0, 0, 1000, 600));
        CutOn(item, First);
        store.UndoCut(First);
        var back = store.Load().Value.Items.Single();
        Assert.Equal((item.Id, First), (back.Id, back.ReservedBy!));
        Assert.Null(back.UsedAt);
        Assert.Throws<ShopDataException>(() => store.UndoCut(First));
        // The code was written on a piece once already.
        Assert.Equal("T-003", CutOn(item, First).Single().Code);
    }

    [Fact]
    public void UndoCut_RefusesWhenTheLeftoverIsPromised()
    {
        var added = CutOn(store.Add(Material, Region.Rectangle(0, 0, 1000, 600)), First).Single();
        store.Reserve(added.Id, Second);
        Assert.Contains(added.Code, Assert.Throws<ShopDataException>(() => store.UndoCut(First)).Message);
        Assert.Equal(2, store.Load().Value.Items.Count);
    }

    [Fact]
    public void ToStock_KeepsTheShapeAndAFairPrice()
    {
        var corner = Region.Rectangle(0, 0, 1000, 600).Subtract(Region.Rectangle(0, 0, 400, 200));
        var stock = OffcutStore.ToStock(store.Add(Material, corner), Prices);
        Assert.Equal((1000.0, 600.0), (stock.LengthMm, stock.WidthMm));
        Assert.Equal(1, stock.Quantity);
        Assert.NotNull(stock.Outline);
        // 0.52 m² of an 892,000 sheet of 2.9768 m².
        Assert.InRange(stock.PriceVnd, 155_818, 155_820);
        Assert.Null(OffcutStore.ToStock(store.Add(Material, Region.Rectangle(0, 0, 500, 300)), Prices).Outline);
    }

    /// <summary>Cuts a 400 x 590 part at the left of the piece and keeps what the planner proposes.</summary>
    private IReadOnlyList<Offcut> CutOn(Offcut item, string orderNumber)
    {
        var part = new CutPart
        {
            Id = "a",
            Name = "a",
            Shape = Region.Rectangle(0, 0, 400, 590),
            MaterialId = Material,
        };
        var sheet = new CutSheet(1, OffcutStore.ToStock(item, Prices), [new PlacedPart(part, 5, 5, 0)]);
        var plan = new CutPlan(Material, [sheet], []);
        return store.MarkCut(orderNumber, [plan], OffcutPlanner.Propose(plan, Prices));
    }

    [Fact]
    public void PutBack_ReturnsAPieceUnlessAnOrderCutIt()
    {
        var loose = store.Add(Material, Region.Rectangle(0, 0, 500, 400));
        store.MarkUsed(loose.Id);
        store.PutBack(loose.Id);
        Assert.Single(store.Available(Material));

        CutOn(loose, First);
        Assert.Contains(First, Assert.Throws<ShopDataException>(() => store.PutBack(loose.Id)).Message);
    }
}
