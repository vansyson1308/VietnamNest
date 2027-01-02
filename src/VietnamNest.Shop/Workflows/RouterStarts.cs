using VietnamNest.Shop.Cutting.Export;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Workflows;

/// <summary>
/// Bit, speed and depth to start a test cut from, on the slow side for a light 1325 router. Sources:
/// research 2, 3.4 (one-flute 3.175 mm bit).
/// </summary>
internal static class RouterStarts
{
    public const double UsualBitMm = 3.175;

    public static RouterSettings For(SheetMaterial material, RouterZero zero)
    {
        var (feed, depth, speed) = material.Family switch
        {
            MaterialFamily.Formex => (1600, 2.5, 16000),
            MaterialFamily.AluComposite => (1100, 1.7, 18000),
            MaterialFamily.Acrylic or MaterialFamily.AcrylicMirror => (1000, 1.0, 18000),
            MaterialFamily.Wood => (1500, 1.5, 18000),
            _ => (600, 0.5, 18000),
        };
        return new RouterSettings
        {
            Zero = zero,
            ThicknessMm = material.ThicknessMm,
            ToolDiameterMm = UsualBitMm,
            DepthPerPassMm = depth,
            FeedMmPerMinute = feed,
            SpindleRpm = speed,
            MarkDepthMm = Math.Min(0.3, material.ThicknessMm / 4),
        };
    }
}
