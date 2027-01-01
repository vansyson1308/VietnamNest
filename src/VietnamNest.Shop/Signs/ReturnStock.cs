using System.Globalization;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Signs;

/// <summary>What the sides are made from: how thick, in which heights, and how long one length is.</summary>
internal sealed record ReturnStock
{
    // Used until the shop's price book names the strip itself.
    private static readonly ReturnMaterial[] Known =
    [
        new() { Id = "thanh-formex-5", Name = "Formex 5 mm", ThicknessMm = 5, SheetMaterialId = "formex-5" },
        new()
        {
            Id = "thanh-nhom-0.6",
            Name = "Nhôm cuộn 0.6 mm",
            ThicknessMm = 0.6,
            Heights = [new(40, 0), new(50, 0), new(60, 0), new(80, 0), new(100, 0)],
        },
        new() { Id = "thanh-inox-0.6", Name = "Inox 0.6 mm", ThicknessMm = 0.6, SheetMaterialId = "inox-304-0.6" },
        new() { Id = "thanh-ton-1.0", Name = "Tôn 1.0 mm", ThicknessMm = 1, SheetMaterialId = "ton-1.0" },
    ];

    // Kept free at both ends of a sheet.
    private const double SheetMargin = 10;
    private const double UsualSheetLength = 2440;

    public required string Id { get; init; }
    public required string Name { get; init; }
    public required double ThicknessMm { get; init; }

    /// <summary>Heights sold as coil, smallest first; empty when strips are cut from sheet.</summary>
    public required IReadOnlyList<double> Heights { get; init; }

    public string? SheetMaterialId { get; init; }

    /// <summary>Longest strip in one piece; null for coil.</summary>
    public double? LongestMm { get; init; }

    public static double ThicknessOf(string id, PriceBook? prices) =>
        prices?.Returns.FirstOrDefault(strip => strip.Id == id && strip.ThicknessMm > 0)?.ThicknessMm
            ?? Known.FirstOrDefault(strip => strip.Id == id)?.ThicknessMm ?? ThicknessInName(id);

    public static ReturnStock Find(string id, PriceBook prices)
    {
        var material = prices.Returns.FirstOrDefault(strip => strip.Id == id)
            ?? Known.FirstOrDefault(strip => strip.Id == id)
            ?? new ReturnMaterial { Id = id, Name = id };
        var sizes = material.SheetMaterialId is { } sheet ? prices.Material(sheet)?.Sizes ?? [] : [];
        var longest = sizes.Select(size => Math.Max(size.LengthMm, size.WidthMm))
            .DefaultIfEmpty(UsualSheetLength).Max();
        return new ReturnStock
        {
            Id = id,
            Name = material.Name,
            ThicknessMm = ThicknessOf(id, prices),
            Heights = material.Heights.Select(height => height.HeightMm).Order().ToList(),
            SheetMaterialId = material.SheetMaterialId,
            LongestMm = material.SheetMaterialId is null ? null : longest - 2 * SheetMargin,
        };
    }

    // "thanh-nhom-0.8" is 0.8 mm thick.
    private static double ThicknessInName(string id) =>
        double.TryParse(id[(id.LastIndexOf('-') + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var mm)
            ? mm
            : 0;
}
