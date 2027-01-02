#nullable enable
using System.Collections.Generic;
using System.Linq;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Signs.Model;

/// <summary>Which sheets make sense for a layer of a sign, and how changing one changes the sign.</summary>
public static class MaterialChoices
{
    // Thicker metal is not bent into letters.
    private const double ThickestLetterMetal = 3;

    private static readonly MaterialFamily[] Acrylics = [MaterialFamily.Acrylic, MaterialFamily.AcrylicMirror];

    private static readonly MaterialFamily[] Metals =
    [
        MaterialFamily.Stainless, MaterialFamily.StainlessMirror, MaterialFamily.Galvanized, MaterialFamily.Steel,
        MaterialFamily.Aluminium,
    ];

    private static readonly MaterialFamily[] Boards =
        [MaterialFamily.Formex, MaterialFamily.AluComposite, MaterialFamily.Acrylic, MaterialFamily.Wood];

    /// <summary>The sheets to offer for a layer; the one in use is always among them.</summary>
    public static IReadOnlyList<SheetMaterial> For(SignConstruction construction, SignLayer layer, PriceBook prices)
    {
        var current = prices.Material(layer.MaterialId);
        var isFlat = construction.ReturnMaterialId is null && construction.Layers.Count == 1;
        return prices.Materials.Where(material => material.Id == layer.MaterialId
            || isFlat || Suits(layer.Role, current?.Family, material)).ToList();
    }

    /// <summary>The sheets for a background behind the letters.</summary>
    public static IReadOnlyList<SheetMaterial> ForPanel(PriceBook prices) =>
        prices.Materials.Where(material => Boards.Contains(material.Family)
            || Metals.Contains(material.Family) && material.ThicknessMm <= ThickestLetterMetal)
            .OrderBy(material => System.Array.IndexOf(PanelOrder, material.Family)).ToList();

    /// <summary>The layer people see first, whose material the shop changes most.</summary>
    public static SignLayer? FrontOf(SignConstruction construction) =>
        construction.Layers.FirstOrDefault(layer => layer.Role is LayerRole.Face or LayerRole.Panel);

    /// <summary>
    /// The sheet whose color the customer picks: the front's, or that of the acrylic showing through letters
    /// cut out of a plain panel.
    /// </summary>
    public static SheetMaterial? ColoredSheetOf(SignConstruction construction, PriceBook prices)
    {
        var front = prices.Material(FrontOf(construction)?.MaterialId ?? "");
        return TakesColor(front) || !construction.IsPanel ? front : prices.Material(
            construction.Layers.FirstOrDefault(layer => layer.Role == LayerRole.Diffuser)?.MaterialId ?? "");
    }

    public static SignConstruction WithMaterial(SignConstruction construction, LayerRole role, string materialId) =>
        construction with
        {
            Layers = construction.Layers.Select(layer =>
                layer.Role == role ? layer with { MaterialId = materialId } : layer).ToList(),
        };

    /// <summary>Changes the sides, and the play of every part that drops in between them.</summary>
    public static SignConstruction WithSides(SignConstruction construction, string returnId, PriceBook prices)
    {
        var thicker = ThicknessOf(returnId, prices) - ThicknessOf(construction.ReturnMaterialId, prices);
        return construction with
        {
            ReturnMaterialId = returnId,
            Layers = construction.Layers.Select(layer => layer.OffsetMm < 0
                ? layer with { OffsetMm = System.Math.Min(0, layer.OffsetMm - thicker) }
                : layer).ToList(),
        };
    }

    /// <summary>True when the customer picks a color that the sheet's name does not say.</summary>
    public static bool TakesColor(SheetMaterial? material) => SheetColors.IsAny(material)
        || material?.Family is MaterialFamily.Galvanized or MaterialFamily.Steel;

    /// <summary>
    /// The color to go on with when this becomes the front. A colored sheet always has one, so the quote
    /// names the color the picture shows.
    /// </summary>
    public static string ColorFor(SheetMaterial? front, string current) =>
        !TakesColor(front) ? ""
        : current.Length == 0 && SheetColors.IsAny(front) ? SignColors.Choices[0].Name
        : current;

    public static string NameOf(LayerRole role) => role switch
    {
        LayerRole.Face => "Mặt chữ",
        LayerRole.Rim => "Viền",
        LayerRole.Back => "Đáy chữ",
        LayerRole.Core => "Lõi",
        LayerRole.Panel => "Tấm nền",
        _ => "Mica độn sau",
    };

    private static readonly MaterialFamily[] PanelOrder =
    [
        MaterialFamily.AluComposite, MaterialFamily.Formex, MaterialFamily.Acrylic, MaterialFamily.Wood,
        MaterialFamily.Galvanized, MaterialFamily.Steel, MaterialFamily.Aluminium, MaterialFamily.Stainless,
        MaterialFamily.StainlessMirror,
    ];

    private static bool Suits(LayerRole role, MaterialFamily? current, SheetMaterial material) => role switch
    {
        LayerRole.Face or LayerRole.Rim when current is { } family && Metals.Contains(family) =>
            Metals.Contains(material.Family) && material.ThicknessMm <= ThickestLetterMetal,
        LayerRole.Face or LayerRole.Diffuser => Acrylics.Contains(material.Family),
        LayerRole.Rim => Metals.Contains(material.Family) && material.ThicknessMm <= ThickestLetterMetal,
        _ => Boards.Contains(material.Family),
    };

    private static double ThicknessOf(string? returnId, PriceBook prices) =>
        prices.Returns.FirstOrDefault(material => material.Id == returnId)?.ThicknessMm ?? 0;
}
