using VietnamNest.Shop.Leds;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Tests.Signs;

namespace VietnamNest.Shop.Tests.Leds;

public class PowerPickerTests
{
    private static readonly IReadOnlyList<PowerSupply> Supplies = SignSamples.Supplies;

    [Fact]
    public void Pick_FindsTheCheapestSetThatCarriesTheLoad()
    {
        foreach (var watts in new[] { 1, 47.9, 48, 48.1, 96, 100, 191, 193, 319, 321, 400, 512, 700, 1000.5 })
        {
            var picked = PowerPicker.Pick(watts, Supplies);
            var price = picked.Sum(pick => pick.Count * Supply(pick.PowerSupplyId).PriceVnd);
            Assert.True(picked.Sum(pick => pick.Count * Supply(pick.PowerSupplyId).UsableWatts) >= watts);
            Assert.Equal(CheapestByTryingAll(watts), price);
        }
    }

    [Fact]
    public void Pick_MatchesTheWorkedExampleOfATallBuilding()
    {
        // 1,200 modules of 1.2 W with a quarter in reserve take five 400 W supplies used to the full.
        var supply = new PowerSupply { Id = "400", Name = "", RatedWatts = 400, UsableWatts = 400, PriceVnd = 650_000 };
        Assert.Equal(new[] { ("400", 5) }, PowerPicker.Pick(1200 * 1.2 * 1.25, [supply]));
    }

    [Fact]
    public void Pick_UsesTheNamedSupplyAlone() =>
        Assert.Equal(new[] { ("nguon-12v5a", 5) }, PowerPicker.Pick(200, Supplies, "nguon-12v5a"));

    [Fact]
    public void Pick_TakesTheFewestWhenPricesAreMissing()
    {
        var unpriced = Supplies.Select(supply => supply with { PriceVnd = 0 }).ToList();
        Assert.Equal(new[] { ("nguon-12v33a", 1) }, PowerPicker.Pick(300, unpriced));
        Assert.Equal(new[] { ("nguon-12v5a", 1) }, PowerPicker.Pick(20, unpriced));
    }

    [Fact]
    public void Pick_IsEmptyWithoutLoadOrChoice()
    {
        Assert.Empty(PowerPicker.Pick(0, Supplies));
        Assert.Empty(PowerPicker.Pick(100, []));
    }

    private static PowerSupply Supply(string id) => Supplies.Single(supply => supply.Id == id);

    private static long CheapestByTryingAll(double watts)
    {
        var most = (int)Math.Ceiling(watts / Supplies[0].UsableWatts);
        var counts = from a in Enumerable.Range(0, most + 1)
                     from b in Enumerable.Range(0, most / 2 + 2)
                     from c in Enumerable.Range(0, most / 4 + 2)
                     from d in Enumerable.Range(0, most / 6 + 2)
                     select new[] { a, b, c, d };
        return counts.Where(count => count.Zip(Supplies, (n, supply) => n * supply.UsableWatts).Sum() >= watts)
            .Min(count => count.Zip(Supplies, (n, supply) => n * supply.PriceVnd).Sum());
    }
}
