using System.Text.Json;
using VietnamNest.Shop.Mockups;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Storage;
using VietnamNest.Shop.Tests.Mockups;

namespace VietnamNest.Shop.Tests.Storage;

public sealed class PhotoStoreTests : IDisposable
{
    private static readonly byte[] Photo = [0xFF, 0xD8, 1, 2, 3, 0xFF, 0xD9];

    private readonly TestFolder folder = new();

    public void Dispose() => folder.Dispose();

    [Fact]
    public void Add_KeepsEqualPhotosOnce()
    {
        var store = new PhotoStore(folder.Shop);
        var name = store.Add(Photo);
        Assert.Equal(name, store.Add([.. Photo]));
        Assert.NotEqual(name, store.Add([.. Photo, 0]));
        Assert.Equal(Photo, store.Read(name));
        Assert.Equal(2, Directory.GetFiles(folder.PathOf("don-hang", "anh")).Length);
    }

    [Theory]
    [InlineData("../../xuong.json")]
    [InlineData("000000000000000000000000.jpg")]
    [InlineData("")]
    public void Read_SaysThatAPhotoIsGone(string name)
    {
        var error = Assert.Throws<ShopDataException>(() => new PhotoStore(folder.Shop).Read(name));
        Assert.Equal(DataFault.Missing, error.Fault);
    }

    [Fact]
    public void Backup_TakesPhotosAlong()
    {
        var name = new PhotoStore(folder.Shop).Add(Photo);
        new OrderStore(folder.Shop).Create(SampleOrders.Simple());
        using var elsewhere = new TestFolder();
        var zip = elsewhere.PathOf("sao-luu.zip");
        Assert.Equal(1, new BackupService(folder.Shop).Create(zip).OrderCount);

        using var target = new TestFolder();
        new BackupService(target.Shop).Restore(zip);
        Assert.Equal(Photo, new PhotoStore(target.Shop).Read(name));
        Assert.Single(new OrderStore(target.Shop).List().Orders);
    }

    [Fact]
    public void Order_SavesAMockupWhole()
    {
        var mockup = MockupSamples.On(StreetPhoto.Usual()) with
        {
            FrameAspect = 3.15,
            CenterX = 0.4,
            Scale = 1.25,
            IsNight = true,
            Sun = Sunlight.FromRight,
            HidesOldSign = true,
            Covers = [new CoverStroke([new PixelPoint(10.5, 20), new PixelPoint(30, 40.5)], 12, true)],
            IsInQuote = false,
        };
        var order = new OrderStore(folder.Shop).Create(
            SampleOrders.Simple() with { Mockups = [new OrderMockup(0, mockup)] });
        var read = Assert.Single(new OrderStore(folder.Shop).Load(order.Number).Mockups);
        Assert.Equal(0, read.Sign);
        Assert.Equal(mockup.Covers[0].Points, read.Mockup.Covers[0].Points);
        Assert.Equal(mockup, read.Mockup with { Covers = mockup.Covers });
    }

    /// <summary>Orders saved before there were mockups still open.</summary>
    [Fact]
    public void Order_WithoutMockups_StillOpens()
    {
        var saved = JsonSerializer.Serialize(SampleOrders.Simple(), ShopJson.Options);
        var older = saved.Replace("\"Mockups\":[],", "");
        Assert.NotEqual(saved, older);
        Assert.Empty(JsonSerializer.Deserialize<Order>(older, ShopJson.Options)!.Mockups);
    }
}
