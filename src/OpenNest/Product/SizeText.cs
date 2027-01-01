#nullable enable
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;

namespace OpenNest.Product;

/// <summary>Sizes in whole millimeters, as people read them off a tape measure.</summary>
internal static class SizeText
{
    public static string Of(double width, double height) =>
        $"{PriceText.Number(width, 0)} × {PriceText.Number(height, 0)} mm";

    public static string Of(Region shape) => Of(shape.Width, shape.Height);
}
