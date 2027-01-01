#nullable enable
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using Clipper2Lib;

namespace OpenNest.Product.Pages.Signs.Drawing;

/// <summary>How a drawing in millimeters, Y up, lands on the screen.</summary>
internal readonly record struct SceneView(float Scale, float Left, float Bottom)
{
    // Finer than a screen shows; curves are drawn with far more points than that.
    private const double CoarsestPixel = 0.4;

    public PointF ToScreen(double x, double y) => new((float)(Left + x * Scale), (float)(Bottom - y * Scale));

    public PointD ToDrawing(PointF point) => new((point.X - Left) / Scale, (Bottom - point.Y) / Scale);

    public RectangleF ToScreen(RectD box)
    {
        var corner = ToScreen(box.left, box.bottom);
        return new RectangleF(corner.X, corner.Y, (float)box.Width * Scale, (float)box.Height * Scale);
    }

    /// <summary>The view that shows all of a box with a margin around it.</summary>
    public static SceneView Fit(RectD box, RectangleF screen)
    {
        var scale = (float)System.Math.Min(screen.Width / System.Math.Max(1, box.Width),
            screen.Height / System.Math.Max(1, box.Height));
        scale = System.Math.Max(scale, 1e-4f);
        var left = screen.X + (screen.Width - (float)box.Width * scale) / 2 - (float)box.left * scale;
        var bottom = screen.Bottom - (screen.Height - (float)box.Height * scale) / 2 + (float)box.top * scale;
        return new SceneView(scale, left, bottom);
    }

    /// <summary>Zooms so that the point under the mouse stays where it is.</summary>
    public SceneView ZoomAt(PointF point, float factor) => new(Scale * factor,
        point.X - (point.X - Left) * factor, point.Y + (Bottom - point.Y) * factor);

    public SceneView Move(float dx, float dy) => this with { Left = Left + dx, Bottom = Bottom + dy };

    public GraphicsPath ToPath(PathsD paths, float dx = 0, float dy = 0)
    {
        var result = new GraphicsPath(FillMode.Alternate);
        foreach (var path in paths)
        {
            var points = new PointF[path.Count];
            var count = 0;
            foreach (var point in path)
            {
                var at = ToScreen(point.x, point.y);
                if (count > 0 && IsSame(points[count - 1], at))
                    continue;
                points[count++] = new PointF(at.X + dx, at.Y + dy);
            }
            if (count > 2)
                result.AddPolygon(points.AsSpan(0, count).ToArray());
        }
        return result;

        bool IsSame(PointF a, PointF b) =>
            System.Math.Abs(a.X - dx - b.X) < CoarsestPixel && System.Math.Abs(a.Y - dy - b.Y) < CoarsestPixel;
    }
}
