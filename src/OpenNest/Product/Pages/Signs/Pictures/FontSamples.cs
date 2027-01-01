#nullable enable
using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Signs.Pictures;

/// <summary>
/// A few words drawn with a font's own outlines, so old .VnTime and VNI fonts and fonts that Windows does
/// not know show as they will be cut. Each sample is made once, in the background.
/// </summary>
internal sealed class FontSamples(InstalledFonts fonts)
{
    private const double CapHeight = 100;
    private const double ChordTolerance = 0.6;
    private const int MostKept = 3000;

    private readonly TextShaper shaper = new(fonts);
    private readonly ConcurrentDictionary<(FontChoice Font, string Text), Lazy<Task<Sample>>> samples = new();

    private sealed record Sample(PointF[][] Outlines, RectangleF Bounds);

    /// <summary>
    /// Draws the sample at the left of the box. While it is still being made it draws nothing and calls
    /// <paramref name="whenReady"/> later, on a background thread.
    /// </summary>
    public void Draw(Graphics graphics, FontChoice font, string text, RectangleF box, Color color, Action whenReady)
    {
        if (samples.Count > MostKept)
            samples.Clear();
        var task = samples.GetOrAdd((font, text), key => new Lazy<Task<Sample>>(() => Task.Run(() => Make(key.Font,
            key.Text)))).Value;
        if (!task.IsCompletedSuccessfully)
        {
            task.ContinueWith(_ => whenReady(), TaskScheduler.Default);
            return;
        }
        var sample = task.Result;
        if (sample.Outlines.Length == 0)
            return;
        var scale = System.Math.Min(box.Height / sample.Bounds.Height, box.Width / sample.Bounds.Width);
        var state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TranslateTransform(box.X, box.Y + (box.Height + sample.Bounds.Height * scale) / 2);
        graphics.ScaleTransform(scale, -scale);
        graphics.TranslateTransform(-sample.Bounds.X, -sample.Bounds.Y);
        using var path = new GraphicsPath(FillMode.Winding);
        foreach (var outline in sample.Outlines)
            path.AddPolygon(outline);
        using var brush = new SolidBrush(color);
        graphics.FillPath(brush, path);
        graphics.Restore(state);
    }

    private Sample Make(FontChoice font, string text)
    {
        var shaped = shaper.Shape([new SignLine { Text = text, Font = font, CapHeightMm = CapHeight }]);
        var outlines = shaped.Curves.SelectMany(curve => curve.Flatten(ChordTolerance))
            .Where(path => path.Count > 2)
            .Select(path => path.Select(point => new PointF((float)point.x, (float)point.y)).ToArray()).ToArray();
        if (outlines.Length == 0)
            return new Sample([], RectangleF.Empty);
        var points = outlines.SelectMany(outline => outline).ToList();
        var (left, bottom) = (points.Min(point => point.X), points.Min(point => point.Y));
        var (right, top) = (points.Max(point => point.X), points.Max(point => point.Y));
        return new Sample(outlines, new RectangleF(left, bottom, System.Math.Max(1, right - left),
            System.Math.Max(1, top - bottom)));
    }
}
