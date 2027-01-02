#nullable enable
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>Drawing the shop controls share.</summary>
internal static class Painting
{
    public const TextFormatFlags OneLine = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter
        | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;

    public const TextFormatFlags Wrapped = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;

    public static GraphicsPath Rounded(RectangleF box, float radius)
    {
        var path = new GraphicsPath();
        var size = System.Math.Min(radius * 2, System.Math.Min(box.Width, box.Height));
        if (size <= 0)
        {
            path.AddRectangle(box);
            return path;
        }
        path.AddArc(box.X, box.Y, size, size, 180, 90);
        path.AddArc(box.Right - size, box.Y, size, size, 270, 90);
        path.AddArc(box.Right - size, box.Bottom - size, size, size, 0, 90);
        path.AddArc(box.X, box.Bottom - size, size, size, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>Fills a rounded box and draws its border one pixel wide, inside the box.</summary>
    public static void Box(Graphics graphics, Rectangle box, Color fill, Color border, float radius = Theme.Radius)
    {
        if (box.Width <= 1 || box.Height <= 1)
            return;
        var before = graphics.SmoothingMode;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Rounded(new RectangleF(box.X + 0.5f, box.Y + 0.5f, box.Width - 1, box.Height - 1), radius);
        using var brush = new SolidBrush(fill);
        graphics.FillPath(brush, path);
        if (border.A > 0)
        {
            using var pen = new Pen(border);
            graphics.DrawPath(pen, path);
        }
        graphics.SmoothingMode = before;
    }

    /// <summary>
    /// The ring that shows where the keyboard is. White on a filled button, where blue would not show.
    /// </summary>
    public static void FocusRing(Graphics graphics, Rectangle box, bool isOnDark = false)
    {
        if (box.Width < 12 || box.Height < 12)
            return;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Rounded(new RectangleF(box.X + 2.5f, box.Y + 2.5f, box.Width - 5, box.Height - 5),
            Theme.Radius - 2);
        using var pen = new Pen(isOnDark ? Color.White : Theme.Accent, 1.5f);
        graphics.DrawPath(pen, path);
        graphics.SmoothingMode = SmoothingMode.Default;
    }

    public static Size Measure(string text, Font font) => TextRenderer.MeasureText(text, font,
        new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

    public static Size Measure(string text, Font font, int width) =>
        TextRenderer.MeasureText(text, font, new Size(System.Math.Max(1, width), int.MaxValue), Wrapped);

    /// <summary>The color behind a control, for the corners its rounded shape leaves open.</summary>
    public static Color Behind(Control control) => control.Parent?.BackColor ?? Theme.Page;
}
