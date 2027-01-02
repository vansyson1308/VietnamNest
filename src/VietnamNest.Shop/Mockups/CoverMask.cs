using System.Numerics;

namespace VietnamNest.Shop.Mockups;

/// <summary>Where the photo stays in front of the sign: cables, branches, whatever the shop brushed over.</summary>
internal sealed class CoverMask
{
    private const float Different = 0.045f;
    private const float QuiteDifferent = 0.16f;
    private const int WallColumns = 90;

    private readonly PixelImage photo;
    private readonly PixelImage wall;
    private readonly byte[] kept;

    private CoverMask(PixelImage photo)
    {
        this.photo = photo;
        // So coarse that a thin cable hardly changes it: the color of the wall around.
        wall = photo.Shrink(WallColumns);
        kept = new byte[photo.Width * photo.Height];
    }

    /// <summary>0 shows the sign, 1 the photo. Null when nothing was brushed.</summary>
    /// <param name="factor">From the strokes' own pixels to the photo's.</param>
    public static CoverMask? Of(IReadOnlyList<CoverStroke> strokes, PixelImage photo, double factor)
    {
        if (strokes.Count == 0)
            return null;
        var mask = new CoverMask(photo);
        foreach (var stroke in strokes)
            mask.Paint(stroke, factor);
        return mask;
    }

    public float At(int x, int y) => kept[y * photo.Width + x] / 255f;

    private void Paint(CoverStroke stroke, double factor)
    {
        var points = stroke.Points.Select(p => p.Times(factor)).ToList();
        var radius = Math.Max(1, stroke.Radius * factor);
        for (var i = 0; i < points.Count; i++)
        {
            var (a, b) = (points[Math.Max(0, i - 1)], points[i]);
            var (left, right) = Range(Math.Min(a.X, b.X), Math.Max(a.X, b.X), photo.Width);
            var (top, bottom) = Range(Math.Min(a.Y, b.Y), Math.Max(a.Y, b.Y), photo.Height);
            Parallel.For(top, bottom, y =>
            {
                for (var x = left; x < right; x++)
                    Paint(x, y, radius - Distance(new PixelPoint(x + 0.5, y + 0.5), a, b), stroke.KeepsAll);
            });
        }

        (int, int) Range(double low, double high, int size) =>
            ((int)Math.Clamp(low - radius, 0, size), (int)Math.Clamp(Math.Ceiling(high + radius), 0, size));
    }

    private void Paint(int x, int y, double inside, bool keepsAll)
    {
        var share = (float)Math.Clamp(inside / 1.5 + 0.5, 0, 1);
        if (share <= 0)
            return;
        if (!keepsAll)
            share *= Tones.Smooth(Different, QuiteDifferent, DifferenceAt(x, y));
        var at = y * photo.Width + x;
        kept[at] = Math.Max(kept[at], (byte)(share * 255));
    }

    /// <summary>How far a pixel is from the wall's color, as the eye counts it.</summary>
    private float DifferenceAt(int x, int y)
    {
        var at = photo.At(x, y);
        var there = wall.At(x * wall.Width / photo.Width, y * wall.Height / photo.Height);
        var (own, around) = (Read(photo.Pixels, at), Read(wall.Pixels, there));
        return Vector3.Distance(own, around);

        static Vector3 Read(byte[] pixels, int i) => new Vector3(pixels[i], pixels[i + 1], pixels[i + 2]) / 255;
    }

    private static double Distance(PixelPoint p, PixelPoint a, PixelPoint b)
    {
        var (dx, dy) = (b.X - a.X, b.Y - a.Y);
        var squared = dx * dx + dy * dy;
        var along = squared == 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / squared, 0, 1);
        return p.DistanceTo(new PixelPoint(a.X + along * dx, a.Y + along * dy));
    }
}
