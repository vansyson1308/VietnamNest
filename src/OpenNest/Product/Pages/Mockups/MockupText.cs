#nullable enable
using System.Linq;
using VietnamNest.Shop.Mockups;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages.Mockups;

/// <summary>What is said about a mockup, on screen and on the picture itself.</summary>
internal static class MockupText
{
    public static string SizeOf(double width, double height) =>
        $"{PriceText.Number(width, 0)} × {PriceText.Number(height, 0)} mm";

    /// <summary>Under the sign's size: how it stands to the order.</summary>
    public static string ScaleOf(MockupDesk desk)
    {
        if (desk.IsOrderSize)
            return "Đúng cỡ trong đơn.";
        var percent = PriceText.Number(desk.Mockup.Scale * 100, 0);
        return desk.Mockup.Scale > 1 ? $"Trên ảnh đang to hơn đơn, bằng {percent}%."
            : $"Trên ảnh đang nhỏ hơn đơn, bằng {percent}%.";
    }

    /// <summary>The frame's size, worked out from the ruler.</summary>
    public static string FrameOf(MockupDesk desk) => desk.View is not { } view
        ? "Bốn góc chưa thành một mảng tường. Kéo lại cho khung vuông vắn theo tường."
        : !view.IsToScale ? "Gõ độ dài thật để biển lên đúng cỡ."
        : $"Khung tường: ngang {PriceText.Number(view.WidthMm, 0)}, cao {PriceText.Number(view.HeightMm, 0)} mm.";

    /// <summary>The line at the lower left of the picture.</summary>
    public static string ShopLine(ShopProfile shop) =>
        string.Join(" · ", new[] { shop.Name.Trim(), shop.Phone.Trim() }.Where(text => text.Length > 0));

    /// <summary>
    /// The line at the lower right of the picture. Nobody may take it for a photo of the finished sign.
    /// </summary>
    public static string Caption(SignMockup mockup, double width, double height) => mockup.Ruler.LengthMm is null
        ? "Hình minh hoạ, cỡ biển trên ảnh là ước chừng"
        : $"Biển {SizeOf(width, height)} · Hình minh hoạ";
}
