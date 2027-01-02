#nullable enable
using System.Drawing;
using System.Windows.Forms;
using VietnamNest.Shop.Orders;

namespace OpenNest.Product.Controls;

/// <summary>A small colored label for an order's status.</summary>
internal static class StatusChip
{
    private const int ChipHeight = 26;

    public static int WidthOf(OrderStatus status) => Painting.Measure(StatusText.Of(status), Theme.SmallBold)
        .Width + 18;

    public static void Draw(Graphics graphics, Rectangle box, OrderStatus status)
    {
        var (text, back) = StatusText.ColorsOf(status);
        var chip = new Rectangle(box.X, box.Y + (box.Height - ChipHeight) / 2,
            System.Math.Min(box.Width, WidthOf(status)), ChipHeight);
        Painting.Box(graphics, chip, back, Color.Transparent, ChipHeight / 2f);
        TextRenderer.DrawText(graphics, StatusText.Of(status), Theme.SmallBold, chip, text,
            Painting.OneLine | TextFormatFlags.HorizontalCenter);
    }
}
