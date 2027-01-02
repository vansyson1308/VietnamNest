#nullable enable
using System.Drawing;
using System.Windows.Forms;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages.Signs.Pictures;

/// <summary>Dimension lines the way drawings show them. Places are on the screen, lengths in millimeters.</summary>
internal static class Dimensions
{
    private const float Tick = 5;
    private const float TextGap = 4;

    public static string Text(double mm) => $"{PriceText.Number(mm, 0)} mm";

    public static void Horizontal(Graphics graphics, float left, float right, float y, double mm, Color color,
        Color behind)
    {
        using var pen = new Pen(color);
        graphics.DrawLine(pen, left, y, right, y);
        graphics.DrawLine(pen, left, y - Tick, left, y + Tick);
        graphics.DrawLine(pen, right, y - Tick, right, y + Tick);
        var size = Measure(mm);
        Label(graphics, mm, new PointF((left + right - size.Width) / 2, y - size.Height / 2f), size, color, behind);
    }

    /// <summary>True when the length is long enough on screen to have its number in the middle of its line.</summary>
    public static bool HasRoom(float top, float bottom, double mm) =>
        bottom - top > Measure(mm).Width + 2 * TextGap + 2 * Tick;

    /// <summary>A number longer than its line stands beside the line, to the right of it.</summary>
    public static void Vertical(Graphics graphics, float x, float top, float bottom, double mm, Color color,
        Color behind)
    {
        using var pen = new Pen(color);
        graphics.DrawLine(pen, x, top, x, bottom);
        graphics.DrawLine(pen, x - Tick, top, x + Tick, top);
        graphics.DrawLine(pen, x - Tick, bottom, x + Tick, bottom);
        var size = Measure(mm);
        var state = graphics.Save();
        var hasRoom = HasRoom(top, bottom, mm);
        graphics.TranslateTransform(hasRoom ? x : x + Tick + size.Height / 2f, (top + bottom) / 2);
        graphics.RotateTransform(-90);
        using var back = new SolidBrush(behind);
        using var ink = new SolidBrush(color);
        if (hasRoom)
        {
            graphics.FillRectangle(back, -size.Width / 2f - TextGap, -size.Height / 2f, size.Width + 2 * TextGap,
                size.Height);
        }
        graphics.DrawString(Text(mm), Theme.Small, ink, -size.Width / 2f, -size.Height / 2f);
        graphics.Restore(state);
    }

    private static void Label(Graphics graphics, double mm, PointF at, Size size, Color color, Color behind)
    {
        using var back = new SolidBrush(behind);
        graphics.FillRectangle(back, at.X - TextGap, at.Y, size.Width + 2 * TextGap, size.Height);
        TextRenderer.DrawText(graphics, Text(mm), Theme.Small, Point.Round(at), color, TextFormatFlags.NoPrefix);
    }

    private static Size Measure(double mm) => TextRenderer.MeasureText(Text(mm), Theme.Small);
}
