using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Leds;

/// <summary>Chooses the cheapest set of power supplies that carries a load.</summary>
public static class PowerPicker
{
    /// <summary>
    /// The supplies to buy, largest first. A named supply is used alone. Without prices for all of them
    /// the fewest supplies win. Empty when there is no load or nothing to choose from.
    /// </summary>
    public static IReadOnlyList<(string PowerSupplyId, int Count)> Pick(
        double watts, IReadOnlyList<PowerSupply> supplies, string? powerSupplyId = null)
    {
        var usable = supplies.Where(supply => supply.UsableWatts >= 1).ToList();
        if (usable.Find(supply => supply.Id == powerSupplyId) is { } named)
            usable = [named];
        if (watts <= 0 || usable.Count == 0)
            return [];
        var best = CheapestSet(watts, usable);
        return usable.Zip(best, (supply, count) => (Supply: supply, Count: count))
            .Where(pick => pick.Count > 0)
            .OrderByDescending(pick => pick.Supply.UsableWatts)
            .Select(pick => (pick.Supply.Id, pick.Count))
            .ToList();
    }

    // Builds the cheapest set for every whole watt up to the load; each set adds one supply to a smaller one.
    private static int[] CheapestSet(double watts, List<PowerSupply> supplies)
    {
        var priced = supplies.All(supply => supply.PriceVnd > 0);
        var load = (int)Math.Ceiling(watts - 1e-9);
        var cost = new (long Price, int Count, double Spare)[load + 1];
        var added = new int[load + 1];
        for (var need = 1; need <= load; need++)
        {
            cost[need] = (long.MaxValue, 0, 0);
            for (var i = 0; i < supplies.Count; i++)
            {
                var rest = Math.Max(0, need - (int)supplies[i].UsableWatts);
                if (rest == need)
                    continue;
                var (price, count, spare) = cost[rest];
                var total = (priced ? price + supplies[i].PriceVnd : 0, count + 1, spare + supplies[i].UsableWatts);
                if (total.CompareTo(cost[need]) < 0)
                    (cost[need], added[need]) = (total, i);
            }
        }
        var counts = new int[supplies.Count];
        for (var need = load; need > 0; need = Math.Max(0, need - (int)supplies[added[need]].UsableWatts))
            counts[added[need]]++;
        return counts;
    }
}
