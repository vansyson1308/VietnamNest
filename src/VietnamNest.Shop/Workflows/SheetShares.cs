using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Workflows;

/// <summary>
/// Shares the price of the sheets among the signs cut from them, by the area each one takes. The shares add
/// up to the price of the sheets to the dong. Leftovers worth keeping are taken off on lines of their own.
/// </summary>
internal sealed class SheetShares(PriceBook prices, int signCount)
{
    /// <param name="plans">The sheets that hold sign parts, without customer drawings.</param>
    /// <returns>For each sign, the cost lines of each material it uses.</returns>
    public IReadOnlyList<IReadOnlyDictionary<string, IReadOnlyList<CostLine>>> Split(IReadOnlyList<CutPlan> plans,
        IReadOnlyList<OffcutProposal> leftovers)
    {
        var shares = Enumerable.Range(0, signCount)
            .Select(_ => new Dictionary<string, IReadOnlyList<CostLine>>()).ToList();
        foreach (var plan in plans.Where(plan => plan.Sheets.Count > 0))
        {
            if (prices.Material(plan.MaterialId) is not { } material
                || SheetPricing.PerSquareMeter(material, plan) <= 0)
                continue;
            var kept = leftovers.Where(piece => piece.MaterialId == material.Id && piece.Color == plan.Color)
                .Sum(piece => piece.ValueVnd);
            var name = SheetColors.NameOf(material, plan.Color);
            var lines = Split(SheetPricing.Opened(material, plan), name, kept, AreasOf(plan));
            for (var sign = 0; sign < signCount; sign++)
            {
                if (lines[sign].Count > 0)
                    shares[sign][material.Id] = [.. shares[sign].GetValueOrDefault(material.Id, []), .. lines[sign]];
            }
        }
        return shares;
    }

    private double[] AreasOf(CutPlan plan)
    {
        var areas = new double[signCount];
        foreach (var placed in plan.Sheets.SelectMany(sheet => sheet.Parts))
            areas[SignCodes.SignOf(placed.Part.Id, signCount)] += placed.Part.Shape.Area;
        return areas;
    }

    private List<CostLine>[] Split(IReadOnlyList<OpenedSheets> opened, string material, long kept,
        double[] areas)
    {
        var lines = areas.Select(_ => new List<CostLine>()).ToArray();
        var users = Enumerable.Range(0, areas.Length).Where(sign => areas[sign] > 0).ToList();
        foreach (var sheets in opened)
        {
            if (users is [var only])
                lines[only].Add(new CostLine(CostGroup.Sheet, sheets.Name, "tấm", sheets.Count, sheets.PriceVnd));
            else
            {
                AddShares(CostGroup.Sheet, $"{sheets.Name}, {sheets.Count} tấm dùng chung",
                    sheets.Count * sheets.PriceVnd);
            }
        }
        if (kept > 0)
            AddShares(CostGroup.Offcut, $"Trừ tấm thừa {material} cất lại kho", -kept);
        return lines;

        void AddShares(CostGroup group, string name, long vnd)
        {
            var parts = Divide(vnd, areas);
            foreach (var sign in users)
                lines[sign].Add(new CostLine(group, name, "phần", 1, parts[sign]));
        }
    }

    /// <summary>Whole dong by weight, adding up to the amount exactly.</summary>
    internal static long[] Divide(long vnd, IReadOnlyList<double> weights)
    {
        var total = weights.Sum();
        var (reached, given) = (0.0, 0L);
        return weights.Select(weight =>
        {
            reached += weight;
            var upTo = total <= 0 ? 0 : SheetPricing.Round(vnd * Math.Min(1, reached / total));
            var share = upTo - given;
            given = upTo;
            return share;
        }).ToArray();
    }
}
