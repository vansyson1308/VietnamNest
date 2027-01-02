#nullable enable
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using Clipper2Lib;
using Region = VietnamNest.Shop.Shapes.Region;

namespace OpenNest.Product.Controls;

/// <summary>Where millimeters with Y up land on the screen.</summary>
internal readonly record struct ViewMap(double Scale, double OffsetX, double OffsetY)
{
    /// <summary>Centers an area in a box, as large as it goes.</summary>
    public static ViewMap Fit(RectD area, RectangleF box)
    {
        var width = System.Math.Max(area.right - area.left, 1e-6);
        var height = System.Math.Max(area.bottom - area.top, 1e-6);
        var scale = System.Math.Min(box.Width / width, box.Height / height);
        return new ViewMap(scale, box.X + box.Width / 2 - (area.left + area.right) / 2 * scale,
            box.Y + box.Height / 2 + (area.top + area.bottom) / 2 * scale);
    }

    public PointF ToScreen(double x, double y) => new((float)(x * Scale + OffsetX), (float)(OffsetY - y * Scale));

    public PointD ToWorld(PointF point) => new((point.X - OffsetX) / Scale, (OffsetY - point.Y) / Scale);

    /// <summary>Zooms by a factor and keeps what is under the point where it is.</summary>
    public ViewMap Zoom(double factor, PointF around) => new(Scale * factor,
        around.X - (around.X - OffsetX) * factor, around.Y - (around.Y - OffsetY) * factor);

    public ViewMap Pan(double dx, double dy) => this with { OffsetX = OffsetX + dx, OffsetY = OffsetY + dy };
}

/// <summary>Draws regions and paths given in millimeters.</summary>
internal static class ShapePainter
{
    public static GraphicsPath ToPath(PathsD paths, ViewMap map, bool isClosed = true)
    {
        var drawn = new GraphicsPath(FillMode.Alternate);
        foreach (var path in paths)
        {
            if (path.Count < 2)
                continue;
            var points = new PointF[path.Count];
            for (var i = 0; i < points.Length; i++)
                points[i] = map.ToScreen(path[i].x, path[i].y);
            drawn.StartFigure();
            drawn.AddLines(points);
            if (isClosed)
                drawn.CloseFigure();
        }
        return drawn;
    }

    /// <summary>A small picture of one shape, fitted into a box.</summary>
    public static void DrawThumbnail(Graphics graphics, Region shape, RectangleF box, Color fill, Color line)
    {
        if (shape.IsEmpty)
            return;
        var state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = ToPath(shape.Paths, ViewMap.Fit(shape.Bounds, box));
        using var brush = new SolidBrush(fill);
        using var pen = new Pen(line);
        graphics.FillPath(brush, path);
        graphics.DrawPath(pen, path);
        graphics.Restore(state);
    }
}
