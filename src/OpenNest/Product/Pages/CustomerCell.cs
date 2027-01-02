#nullable enable
using System.Drawing;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Storage;

namespace OpenNest.Product.Pages;

/// <summary>Who an order is for, with what it is under the name: both need the width.</summary>
internal static class CustomerCell
{
    public const int RowHeight = 52;

    public static void Draw(Graphics graphics, Rectangle box, object? tag)
    {
        if (tag is OrderSummary order)
            TwoLines.Draw(graphics, box, StatusText.CustomerOf(order), order.Title, "", Theme.Text);
    }
}
