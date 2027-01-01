using System.Text.Json;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Storage;

namespace VietnamNest.Shop.Tests.Storage;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly TestFolder folder = new();

    public void Dispose() => folder.Dispose();

    [Fact]
    public void PriceBook_StartsWithSamplesAndBecomesTheShopsOwn()
    {
        var store = new PriceBookStore(folder.Shop);
        var sample = store.Load();
        Assert.True(sample.Value.IsSample);
        Assert.Null(sample.Problem);

        store.Save(sample.Value with { MinimumJobVnd = 350_000 });
        var saved = new PriceBookStore(folder.Open()).Load().Value;
        Assert.False(saved.IsSample);
        Assert.Equal(350_000, saved.MinimumJobVnd);
        Assert.Equal(new DateOnly(2027, 1, 15), saved.UpdatedOn);
        Assert.Equal(JsonSerializer.Serialize(sample.Value.Materials, ShopJson.Options),
            JsonSerializer.Serialize(saved.Materials, ShopJson.Options));
    }

    [Fact]
    public void PriceBook_FallsBackToTheVersionBeforeABrokenFile()
    {
        var store = new PriceBookStore(folder.Shop);
        store.Save(store.Load().Value with { MinimumJobVnd = 1 });
        store.Save(store.Load().Value with { MinimumJobVnd = 2 });
        File.WriteAllText(folder.Shop.PriceBookFile, "{\"Ver");

        var loaded = store.Load();
        Assert.Equal(1, loaded.Value.MinimumJobVnd);
        Assert.Equal(DataFault.Damaged, loaded.Problem!.Fault);

        store.Save(loaded.Value with { MinimumJobVnd = 3 });
        Assert.Equal(3, store.Load().Value.MinimumJobVnd);
        var aside = Directory.GetFiles(folder.Root, "bang-gia.json.hong-*").Single();
        Assert.Equal("{\"Ver", File.ReadAllText(aside));
    }

    [Fact]
    public void PriceBook_StaysUntouchedWhenANewerVersionSavedIt()
    {
        var store = new PriceBookStore(folder.Shop);
        store.Save(store.Load().Value);
        var newer = File.ReadAllText(folder.Shop.PriceBookFile).Replace("\"Version\":1", "\"Version\":9");
        File.WriteAllText(folder.Shop.PriceBookFile, newer);
        Assert.Equal(DataFault.Newer, store.Load().Problem!.Fault);
        Assert.Throws<ShopDataException>(() => store.Save(SamplePrices.Create()));
        Assert.Equal(newer, File.ReadAllText(folder.Shop.PriceBookFile));
    }

    [Fact]
    public void Profile_FindsItsLogoWhereverTheFolderIs()
    {
        var picture = folder.PathOf("anh-goc.png");
        File.WriteAllBytes(picture, [1, 2, 3]);
        var store = new ShopProfileStore(folder.Shop);
        store.Save(new ShopProfile { Name = "Xưởng Biển Minh", LogoPath = store.ImportLogo(picture) });

        Assert.DoesNotContain(folder.Root, File.ReadAllText(folder.Shop.ProfileFile));
        var loaded = store.Load().Value;
        Assert.Equal("Xưởng Biển Minh", loaded.Name);
        Assert.Equal(folder.PathOf("logo.png"), loaded.LogoPath);
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(loaded.LogoPath!));
        Assert.Throws<ShopDataException>(() => store.ImportLogo("anh.gif"));
    }

    [Fact]
    public void Write_LeavesTheOldFileWhenItFailsHalfway()
    {
        var path = folder.PathOf("thu.json");
        AtomicFile.Write(path, stream => stream.Write("cũ"u8));
        Assert.Throws<InvalidOperationException>(() => AtomicFile.Write(path, stream =>
        {
            stream.Write("mới"u8);
            throw new InvalidOperationException();
        }));
        Assert.Equal("cũ", File.ReadAllText(path));
        Assert.Empty(Directory.GetFiles(folder.Root, "*.tmp"));
    }

    [Fact]
    public void PriceBook_StaysASampleUntilTheShopConfirmsIt()
    {
        var store = new PriceBookStore(folder.Shop);
        store.Save(store.Load().Value with { MinimumJobVnd = 350_000 }, isSample: true);
        Assert.True(store.Load().Value.IsSample);
        Assert.Equal(350_000, store.Load().Value.MinimumJobVnd);
    }
}
