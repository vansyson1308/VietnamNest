namespace VietnamNest.Shop.Pricing;

/// <summary>
/// Which numbers of <see cref="SamplePrices"/> are only assumed. They are the first a shop has to put right, so
/// the price list shows them in another color.
/// </summary>
public static class SampleGuesses
{
    private static readonly HashSet<string> Sheets =
    [
        "alu-trong-nha-4", "inox-vang-guong-0.6", "inox-trang-guong-0.6", "inox-vang-guong-0.8",
        "inox-trang-guong-0.8",
    ];

    private static readonly HashSet<string> Supplies = ["nguon-12v5a", "nguon-12v10a", "nguon-12v20a"];

    private static readonly HashSet<string> SignsByCentimeter =
        ["mica-sang-formex", "mica-sang-nhom", "inox-mat-mica", "inox-hat-chan", "cat-phang"];

    private static readonly HashSet<MaterialFamily> MeasuredSpeeds =
        [MaterialFamily.Steel, MaterialFamily.Stainless, MaterialFamily.Aluminium];

    public static bool IsSheetPrice(string materialId) => Sheets.Contains(materialId);

    /// <summary>Only the 50 mm coil has a published price.</summary>
    public static bool IsReturnPrice(double heightMm) => heightMm != 50;

    public static bool IsSupplyPrice(string supplyId) => Supplies.Contains(supplyId);

    public static bool IsCentimeterPrice(string constructionId) => SignsByCentimeter.Contains(constructionId);

    public static bool IsMeterPrice(CutRate rate) => rate is { Family: MaterialFamily.Formex, ThicknessMm: > 5 };

    public static bool IsPiercePrice(CutRate rate) => rate.Family == MaterialFamily.Aluminium;

    public static bool IsSpeed(CutRate rate) => !MeasuredSpeeds.Contains(rate.Family);
}
