using System.Numerics;

namespace VietnamNest.Shop.Mockups;

/// <summary>Turns a photo taken by day into the same street after dark, pixel by pixel.</summary>
internal sealed class NightPhoto
{
    private const int SkyWidth = 200;
    private const float WallAtNight = 0.085f;
    private const float UsualAverage = 0.28f;

    private static readonly Vector3 Moonlight = new(0.80f, 0.94f, 1.30f);
    private static readonly Vector3 StreetLight = new(1.30f, 1.02f, 0.76f);
    private static readonly Vector3 SkyTop = new(0.006f, 0.010f, 0.026f);
    private static readonly Vector3 SkyLow = new(0.030f, 0.030f, 0.052f);

    private readonly PixelImage photo;
    private readonly float[] sky;
    private readonly int skyHeight;
    private readonly float skyBrightness;
    private readonly bool isNight;
    private readonly float factor;

    public NightPhoto(PixelImage photo, PhotoLight light)
    {
        this.photo = photo;
        isNight = light.IsNight;
        factor = isNight ? 1 : WallAtNight * Math.Clamp(UsualAverage / light.Average, 0.6f, 2.5f);
        var small = photo.Shrink(Math.Max(SkyWidth, SkyWidth * photo.Height / photo.Width));
        skyHeight = small.Height;
        (sky, skyBrightness) = isNight ? (new float[small.Width * small.Height], 1) : FindSky(small);
        SkyColumns = small.Width;
    }

    /// <summary>What lights a surface that has no lamp of its own.</summary>
    public Vector3 Ambient => isNight ? Vector3.One : Moonlight * factor;

    private int SkyColumns { get; }

    public Vector3 At(Vector3 color, int x, int y)
    {
        if (isNight)
            return color;
        var brightness = Tones.Brightness(color);
        var height = y / (float)photo.Height;
        var lamp = Vector3.Lerp(Moonlight, StreetLight, Tones.Smooth(0.35f, 1.05f, height))
            * (0.75f + 0.55f * height);
        // Bright things by day, such as a white wall in the sun, are not that much brighter at night.
        var dark = Vector3.Lerp(new Vector3(brightness), color, 0.75f) * lamp * (factor / (0.75f + 0.55f * brightness));
        var open = SkyAt(x, y);
        if (open <= 0)
            return dark;
        open *= Tones.Smooth(0.5f, 0.85f, brightness / skyBrightness);
        var night = Vector3.Lerp(SkyTop, SkyLow, Math.Min(1, height * 2)) * (0.5f + 0.5f * brightness / skyBrightness);
        return Vector3.Lerp(dark, night, open);
    }

    private float SkyAt(int x, int y)
    {
        var column = (x + 0.5f) * SkyColumns / photo.Width - 0.5f;
        var row = (y + 0.5f) * skyHeight / photo.Height - 0.5f;
        var (left, top) = (Math.Max(0, (int)column), Math.Max(0, (int)row));
        var (right, low) = (Math.Min(SkyColumns - 1, left + 1), Math.Min(skyHeight - 1, top + 1));
        var (alongX, alongY) = (Math.Clamp(column - left, 0, 1), Math.Clamp(row - top, 0, 1));
        var upper = float.Lerp(sky[top * SkyColumns + left], sky[top * SkyColumns + right], alongX);
        var lower = float.Lerp(sky[low * SkyColumns + left], sky[low * SkyColumns + right], alongX);
        return float.Lerp(upper, lower, alongY);
    }

    /// <summary>Bright, even and joined to the upper edge: the sky, also between cables and branches.</summary>
    private static (float[] Sky, float Brightness) FindSky(PixelImage small)
    {
        var colors = Enumerable.Range(0, small.Width * small.Height)
            .Select(i => Tones.Read(small.Pixels, i * PixelImage.BytesPerPixel)).ToArray();
        var brightest = colors.Max(Tones.Brightness);
        var found = new float[colors.Length];
        var open = new Queue<int>();
        for (var x = 0; x < small.Width; x++)
            Visit(x, null);
        while (open.TryDequeue(out var at))
        {
            var x = at % small.Width;
            if (x > 0)
                Visit(at - 1, colors[at]);
            if (x < small.Width - 1)
                Visit(at + 1, colors[at]);
            if (at >= small.Width)
                Visit(at - small.Width, colors[at]);
            if (at + small.Width < colors.Length)
                Visit(at + small.Width, colors[at]);
        }
        var count = found.Count(value => value > 0);
        if (count < colors.Length * 0.02)
            return (new float[colors.Length], 1);
        var brightness = colors.Where((_, i) => found[i] > 0).Average(Tones.Brightness);
        return (Widen(found, small.Width), brightness);

        void Visit(int at, Vector3? from)
        {
            var color = colors[at];
            var isSky = Tones.Brightness(color) > 0.38f * brightest && color.Z > 0.85f * color.X
                && (from is not { } last || Vector3.Distance(last, color) < 0.07f);
            if (found[at] > 0 || !isSky)
                return;
            found[at] = 1;
            open.Enqueue(at);
        }
    }

    /// <summary>One square more on every side: the edge itself is then found in the full picture.</summary>
    private static float[] Widen(float[] found, int width)
    {
        var wide = new float[found.Length];
        for (var i = 0; i < found.Length; i++)
        {
            for (var dy = -width; dy <= width; dy += width)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    var at = i + dy + dx;
                    if (at >= 0 && at < found.Length && Math.Abs(at % width - i % width) <= 1)
                        wide[i] = Math.Max(wide[i], found[at]);
                }
            }
        }
        return wide;
    }
}
