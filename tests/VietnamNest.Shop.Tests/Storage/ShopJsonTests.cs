using System.Text.Json;
using System.Text.RegularExpressions;
using Clipper2Lib;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Storage;

namespace VietnamNest.Shop.Tests.Storage;

public class ShopJsonTests
{
    [Fact]
    public void Region_SurvivesSaving()
    {
        var region = Region.Circle(100, 50, 33.3).Subtract(Region.Rectangle(90, 40, 20, 20))
            .Union(Region.Rectangle(300, 0, 12.3456, 7.0001));
        var saved = JsonSerializer.Serialize(region, ShopJson.Options);
        var read = JsonSerializer.Deserialize<Region>(saved, ShopJson.Options)!;
        Assert.Equal(region.Area, read.Area, 2);
        Assert.Equal(region.Perimeter, read.Perimeter, 2);
        Assert.Equal(region.Paths.Count, read.Paths.Count);
        Assert.Equal(0, region.Subtract(read).Area, 2);
        Assert.False(read.Contains(100, 50));
    }

    [Fact]
    public void Path_IsAPlainListOfRoundedNumbers()
    {
        PathD path = [new PointD(1.23456789, -0.00001), new PointD(10, 20.5)];
        Assert.Equal("[1.2346,0,10,20.5]", JsonSerializer.Serialize(path, ShopJson.Options));
    }

    [Theory]
    [InlineData("[1,2,3]")]
    [InlineData("[1,\"2\"]")]
    [InlineData("[1,1e300]")]
    [InlineData("{}")]
    public void Path_RefusesWhatIsNotAPath(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<PathD>(json, ShopJson.Options));

    [Fact]
    public void Order_SurvivesSavingWhole()
    {
        var order = SampleOrders.Full();
        var saved = JsonSerializer.Serialize(order, ShopJson.Options);
        var read = JsonSerializer.Deserialize<Order>(saved, ShopJson.Options)!;

        Assert.Equal(WithoutNumberLists(saved), WithoutNumberLists(JsonSerializer.Serialize(read, ShopJson.Options)));
        Assert.Equal("CÀ PHÊ AN", read.Signs[0].Name);
        Assert.Equal(-0.3, read.Signs[0].Construction.Layers[0].OffsetMm);
        Assert.Equal(new DateOnly(2027, 2, 1), read.DueOn);
        Assert.Equal(2_450_000, read.Quote.TotalVnd);

        var (sheet, before) = (read.CutPlans[0].Sheets[0], order.CutPlans[0].Sheets[0]);
        Assert.Equal(200, sheet.Parts.Count);
        Assert.Equal(before.SheetArea, sheet.SheetArea, 2);
        Assert.Equal(before.Parts[137].Radians, sheet.Parts[137].Radians);
        Assert.InRange(before.Parts[137].OnSheet().Subtract(sheet.Parts[137].OnSheet()).Area, 0, 0.1);
        Assert.Equal("Hết tấm", read.CutPlans[0].Unplaced[0].Reason);
    }

    /// <summary>Reading a shape may start its boundary at another corner, so shapes are compared by area.</summary>
    private static string WithoutNumberLists(string json) => Regex.Replace(json, @"\[[-\d.,E\[\]]*\]", "[]");

    [Fact]
    public void Order_WritesARepeatedPartOnce()
    {
        var saved = JsonSerializer.Serialize(SampleOrders.Full(), ShopJson.Options);
        Assert.Equal(1, saved.Split("Mặt chữ Ế").Length - 1);
        Assert.True(saved.Length < 60_000, $"{saved.Length} characters");
    }
}
