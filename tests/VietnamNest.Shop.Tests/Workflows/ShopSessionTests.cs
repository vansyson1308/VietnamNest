using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Workflows;

namespace VietnamNest.Shop.Tests.Workflows;

public sealed class ShopSessionTests : IDisposable
{
    private static readonly Customer Retail = new();

    private readonly ShopFloor floor = new();

    private ShopSession Session => floor.Session;

    public void Dispose() => floor.Dispose();

    [Fact]
    public async Task Order_Goes_From_Text_To_Cut_Files_And_Shelf()
    {
        var spec = ShopFloor.Sign("mica-sang-formex", ("AN", 300));
        var draft = Session.DraftSign(spec, Retail);
        Assert.Equal(2, draft.Build.Artwork.Glyphs.Count);
        Assert.NotEmpty(draft.Estimate.Prices);

        var layout = await Session.LayOutAsync([spec], null, Retail, ShopFloor.Quick, null, default);
        Assert.All(layout.Plans, plan => Assert.True(plan.IsComplete));
        var quote = Session.QuoteFor(layout, [null], []);
        Assert.True(quote.TotalVnd > 0);

        var order = Session.Orders.Create(new Order { Id = "", Number = "", Signs = [spec], Quote = quote });
        var machines = Session.DefaultMachines(layout, order.Number);
        var result = Session.ExportCutting(layout, machines, floor.CutFolder, false);
        Assert.True(result.Succeeded, string.Join("\n", result.Notices));
        Assert.Equal(layout.Plans.Sum(plan => plan.Sheets.Count), result.Files.Count);

        var cut = Session.MarkCut(order, layout, layout.Offcuts);
        Assert.Equal(OrderStatus.Cut, cut.Status);
        Assert.Equal(layout.Offcuts.Count, Session.Offcuts.Load().Value.Items.Count);
        var back = Session.UndoCut(cut);
        Assert.Equal(OrderStatus.InProduction, back.Status);
        Assert.Empty(Session.Offcuts.Load().Value.Items);
    }
}
