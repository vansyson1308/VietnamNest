#nullable enable
using System.Drawing;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>A list row of a name, a gray line under it and something short at the right.</summary>
internal static class TwoLines
{
    private const int LineHeight = 22;

    public static void Draw(Graphics graphics, Rectangle box, string text, string detail, string right,
        Color rightColor)
    {
        var rightWidth = right.Length == 0 ? 0 : Painting.Measure(right, Theme.BodyBold).Width + Theme.Gap;
        var width = box.Width - rightWidth;
        var top = box.Y + (box.Height - LineHeight * 2) / 2;
        TextRenderer.DrawText(graphics, text, Theme.Body, new Rectangle(box.X, top, width, LineHeight), Theme.Text,
            Painting.OneLine);
        TextRenderer.DrawText(graphics, detail, Theme.Small, new Rectangle(box.X, top + LineHeight, width, LineHeight),
            Theme.Muted, Painting.OneLine);
        if (rightWidth > 0)
        {
            TextRenderer.DrawText(graphics, right, Theme.BodyBold,
                new Rectangle(box.X + width, box.Y, rightWidth, box.Height),
                rightColor, Painting.OneLine | TextFormatFlags.Right);
        }
    }
}
