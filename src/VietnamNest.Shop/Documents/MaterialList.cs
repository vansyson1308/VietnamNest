using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Documents;

internal sealed record MaterialRow(string Name, string Detail, string Amount);

/// <summary>Everything to fetch from the shelves for one order.</summary>
internal sealed class MaterialList(IReadOnlyList<SignBuild> signs, IReadOnlyList<CutPlan> plans, PriceBook prices)
{
    public IReadOnlyList<MaterialRow> Rows() =>
        [.. Sheets(), .. SheetsNotPlanned(), .. Strips(), .. Modules(), .. PowerSupplies()];

    private IEnumerable<MaterialRow> Sheets() => plans.SelectMany(plan => plan.Sheets.GroupBy(sheet => sheet.Stock.Id)
        .Select(group => (plan.MaterialId, plan.Color, group.First().Stock, Count: group.Count())))
        .Select(item => new MaterialRow(OrderText.MaterialName(item.MaterialId, prices, item.Color),
            OrderText.Joined(item.Stock.OffcutId is null ? "" : item.Stock.Name,
                OrderText.Size(item.Stock.LengthMm, item.Stock.WidthMm)),
            $"{item.Count} tấm"));

    /// <summary>Before the sheets are laid out only the area of the pieces is known.</summary>
    private IEnumerable<MaterialRow> SheetsNotPlanned() => signs
        .SelectMany(sign => sign.Parts.Select(part =>
            (part.MaterialId, part.Color, Area: part.Shape.Area * part.Quantity * sign.Spec.Quantity)))
        .Where(part => plans.All(plan => plan.MaterialId != part.MaterialId || plan.Color != part.Color))
        .GroupBy(part => (part.MaterialId, part.Color))
        .Select(group => new MaterialRow(
            OrderText.MaterialName(group.Key.MaterialId, prices, group.Key.Color), "chưa xếp tấm, chưa tính hao",
            $"{PriceText.Number(group.Sum(part => part.Area) / 1e6)} m²"));

    /// <summary>Sides bought by the meter; those cut from sheet are already among the sheets.</summary>
    private IEnumerable<MaterialRow> Strips() => signs.Where(sign => sign.Returns.Count > 0)
        .Select(sign => (Sign: sign, Sides: SidesOf(sign)))
        .Where(item => item.Sides is not { SheetMaterialId: not null })
        .GroupBy(item => (Name: item.Sides?.Name ?? item.Sign.Spec.Construction.ReturnMaterialId ?? "Thành chữ",
            item.Sign.ReturnDepthMm))
        .Select(group => new MaterialRow(group.Key.Name,
            $"cao {PriceText.Number(group.Key.ReturnDepthMm)} mm, chưa tính hao",
            $"{PriceText.Number(group.Sum(item => item.Sign.ReturnLengthMm * item.Sign.Spec.Quantity) / 1000, 1)} m"));

    private IEnumerable<MaterialRow> Modules() => Lit()
        .GroupBy(item => item.Leds.ModuleId)
        .Select(group => new MaterialRow(ModuleName(group.Key, prices), "",
            $"{group.Sum(item => item.Leds.Positions.Count * item.Copies)} module"));

    private IEnumerable<MaterialRow> PowerSupplies() => Lit()
        .SelectMany(item => item.Leds.PowerSupplies.Select(supply => (supply.PowerSupplyId, supply.Count, item.Copies)))
        .GroupBy(item => item.PowerSupplyId)
        .Select(group => new MaterialRow(PowerName(group.Key, prices), "",
            $"{group.Sum(item => item.Count * item.Copies)} bộ"));

    private IEnumerable<(LedLayout Leds, int Copies)> Lit() => signs
        .Where(sign => sign.Leds is { Positions.Count: > 0 }).Select(sign => (sign.Leds!, sign.Spec.Quantity));

    private ReturnMaterial? SidesOf(SignBuild sign) =>
        prices.Returns.FirstOrDefault(sides => sides.Id == sign.Spec.Construction.ReturnMaterialId);

    public static string ModuleName(string id, PriceBook prices) =>
        prices.LedModules.FirstOrDefault(module => module.Id == id)?.Name ?? id;

    public static string PowerName(string id, PriceBook prices) =>
        prices.PowerSupplies.FirstOrDefault(supply => supply.Id == id)?.Name ?? id;
}
