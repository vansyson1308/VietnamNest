using System.Globalization;

namespace VietnamNest.Shop.Pricing;

/// <summary>Names and numbers the pricing screens and messages share.</summary>
public static class PriceText
{
    /// <summary>At most two decimals with a point, as machines and drawings show them.</summary>
    public static string Number(double value, int decimals = 2) =>
        Math.Round(value, decimals, MidpointRounding.AwayFromZero)
            .ToString("0." + new string('#', decimals), CultureInfo.InvariantCulture);

    public static string Name(MaterialFamily family) => family switch
    {
        MaterialFamily.Acrylic => "Mica",
        MaterialFamily.AcrylicMirror => "Mica gương",
        MaterialFamily.Formex => "Formex",
        MaterialFamily.AluComposite => "Alu",
        MaterialFamily.Stainless => "Inox",
        MaterialFamily.StainlessMirror => "Inox gương",
        MaterialFamily.Steel => "Thép",
        MaterialFamily.Galvanized => "Tôn mạ kẽm",
        MaterialFamily.Aluminium => "Nhôm",
        MaterialFamily.Wood => "Gỗ",
        _ => "Khác",
    };

    public static string Name(RateUnit unit) => unit switch
    {
        RateUnit.PerLetter => "chữ",
        RateUnit.PerMeterOfCut => "m cắt",
        RateUnit.PerMeterOfReturn => "m thành",
        RateUnit.PerSquareMeter => "m²",
        RateUnit.PerLedModule => "module LED",
        RateUnit.PerSign => "bộ",
        RateUnit.PerCuttingJob => "đơn cắt",
        RateUnit.PerDesign => "mẫu",
        RateUnit.PerPanelSquareMeter => "m² tấm nền",
        _ => "giờ máy",
    };
}
