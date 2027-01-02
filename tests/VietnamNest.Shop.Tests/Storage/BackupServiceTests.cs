using System.IO.Compression;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Storage;

namespace VietnamNest.Shop.Tests.Storage;

public sealed class BackupServiceTests : IDisposable
{
    private readonly TestFolder folder = new();
    private readonly TestFolder elsewhere = new();
    private readonly string zip;

    public BackupServiceTests() => zip = elsewhere.PathOf("sao-luu.zip");

    public void Dispose()
    {
        folder.Dispose();
        elsewhere.Dispose();
    }

    [Fact]
    public void Restore_BringsEverythingBackOnAnotherComputer()
    {
        var order = FillShop();
        var info = new BackupService(folder.Shop).Create(zip);
        // Two orders, one removed order, the counter, prices, profile and offcuts.
        Assert.Equal((2, 7), (info.OrderCount, info.FileCount));

        using var target = new TestFolder("2027-01-20T10:00:00");
        var orders = new OrderStore(target.Shop);
        orders.Create(SampleOrders.Simple("Khách cũ trên máy này"));
        orders.List();
        var safety = new BackupService(target.Shop).Restore(zip);

        Assert.Equal(2, orders.List().Orders.Count);
        Assert.Equal(order.Notes, orders.Load(order.Number).Notes);
        Assert.Equal("BG-2701-004", orders.Create(SampleOrders.Simple()).Number);
        Assert.Equal(777, new PriceBookStore(target.Shop).Load().Value.MinimumJobVnd);
        Assert.Equal("Xưởng Biển Minh", new ShopProfileStore(target.Shop).Load().Value.Name);
        Assert.Equal("T-001", new OffcutStore(target.Shop).Load().Value.Items.Single().Code);

        new BackupService(target.Shop).Restore(safety);
        Assert.Equal("Khách cũ trên máy này", orders.List().Orders.Single().CustomerName);
        Assert.Empty(Directory.GetDirectories(target.Root, "khoi-phuc-*"));
    }

    /// <summary>A label T-002 and a paper BG-2701-004 are out in the shop; neither may name a second thing.</summary>
    [Fact]
    public void Restore_NeverGivesOutANumberTwice()
    {
        FillShop();
        var service = new BackupService(folder.Shop);
        service.Create(zip);
        var (orders, offcuts) = (new OrderStore(folder.Shop), new OffcutStore(folder.Shop));
        Assert.Equal("BG-2701-004", orders.Create(SampleOrders.Simple()).Number);
        Assert.Equal("T-002", offcuts.Add("mica-sua-3", Region.Rectangle(0, 0, 300, 300)).Code);

        service.Restore(zip);

        Assert.Equal(2, orders.List().Orders.Count);
        Assert.Equal("BG-2701-005", orders.Create(SampleOrders.Simple()).Number);
        Assert.Equal("T-003", offcuts.Add("mica-sua-3", Region.Rectangle(0, 0, 300, 300)).Code);
    }

    [Fact]
    public void Restore_ChangesNothingWhenTheBackupIsDamaged()
    {
        FillShop();
        var service = new BackupService(folder.Shop);
        service.Create(zip);
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Update))
        {
            archive.GetEntry("bang-gia.json")!.Delete();
            using var writer = new StreamWriter(archive.CreateEntry("bang-gia.json").Open());
            writer.Write("{}");
        }
        Assert.Equal(DataFault.Damaged, Assert.Throws<ShopDataException>(() => service.Restore(zip)).Fault);
        Assert.Equal(2, new OrderStore(folder.Shop).List().Orders.Count);
        Assert.Equal(777, new PriceBookStore(folder.Shop).Load().Value.MinimumJobVnd);
    }

    [Theory]
    [InlineData("../ngoai.json")]
    [InlineData("don-hang/../../ngoai.json")]
    [InlineData("don-hang/..\\\\..\\\\ngoai.json")]
    [InlineData("C:/ngoai.json")]
    public void Restore_RefusesFilesOutsideTheShopFolder(string name)
    {
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            Write(archive, name.Replace("\\\\", "\\"), "{}");
            Write(archive, "vietnamnest-sao-luu.json", "{\"Version\":1,"
                + "\"CreatedAt\":\"2027-01-01T00:00:00\",\"Files\":[{"
                + $"\"Name\":\"{name}\",\"Length\":2,"
                + "\"Sha256\":\"44136FA355B3678A1146AD16F7E8649E94FB4FC21FE77E8310C060F61CAAFF8A\"}]}");
        }
        Assert.Throws<ShopDataException>(() => new BackupService(folder.Shop).Restore(zip));
    }

    [Fact]
    public void Check_RefusesOtherFiles()
    {
        var service = new BackupService(folder.Shop);
        File.WriteAllText(zip, "không phải zip");
        Assert.Equal(DataFault.Damaged, Assert.Throws<ShopDataException>(() => service.Check(zip)).Fault);
        File.Delete(zip);
        Assert.Equal(DataFault.Missing, Assert.Throws<ShopDataException>(() => service.Check(zip)).Fault);
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
            Write(archive, "vietnamnest-sao-luu.json", "{\"Version\":2}");
        Assert.Equal(DataFault.Newer, Assert.Throws<ShopDataException>(() => service.Check(zip)).Fault);
    }

    private Order FillShop()
    {
        var orders = new OrderStore(folder.Shop);
        var first = orders.Create(SampleOrders.Full());
        orders.Create(SampleOrders.Simple());
        orders.Remove(orders.Create(SampleOrders.Simple()).Number);
        orders.List();
        new PriceBookStore(folder.Shop).Save(SamplePrices.Create() with { MinimumJobVnd = 777 });
        new ShopProfileStore(folder.Shop).Save(new ShopProfile { Name = "Xưởng Biển Minh" });
        new OffcutStore(folder.Shop).Add("mica-sua-3", Region.Rectangle(0, 0, 500, 400));
        return first;
    }

    private static void Write(ZipArchive archive, string name, string text)
    {
        using var writer = new StreamWriter(archive.CreateEntry(name).Open());
        writer.Write(text);
    }
}
