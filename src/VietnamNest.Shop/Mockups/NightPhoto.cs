using System.Numerics;

namespace VietnamNest.Shop.Mockups;

/// <summary>Turns a photo taken by day into the same street after dark, pixel by pixel.</summary>
internal sealed class NightPhoto
{
    private const int SkyWidth = 200;
    private const float WallAtNight = 0.11f;
    private const float UsualAverage = 0.28f;

    // How far from the sky's color next to it a pixel may be and still be sky.
    private const float SameSky = 0.035f;
    private const float OtherThanSky = 0.10f;

    private static readonly Vector3 Moonlight = new(0.80f, 0.94f, 1.30f);
    private static readonly Vector3 StreetLight = new(1.30f, 1.02f, 0.76f);
    private static readonly Vector3 SkyTop = new(0.006f, 0.010f, 0.026f);
    private static readonly Vector3 SkyLow = new(0.030f, 0.030f, 0.052f);

    // Squares of the small copy next to each other in an open sky differ less than this.
    private const float EvenSky = 0.05f;

    // How many squares a cable with its blurred sides may take.
    private const int LongestJump = 5;
    private const int EdgeReach = 3;

    private readonly PixelImage photo;
    private readonly float[] sky;
    private readonly Vector3[] skyColors;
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
        (sky, skyColors, skyBrightness) = isNight ? NoSky(small) : FindSky(small);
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
        open *= 1 - Tones.Smooth(SameSky, OtherThanSky, Vector3.Distance(Vector3.SquareRoot(color), SkyColorAt(x, y)));
        // A photo taken darker to hold a bright street holds the sky darker too, or the house would sink into it.
        var exposure = Math.Min(1, factor / WallAtNight);
        var night = Vector3.Lerp(SkyTop, SkyLow, Math.Min(1, height * 2))
            * (exposure * (0.5f + 0.5f * brightness / skyBrightness));
        return Vector3.Lerp(dark, night, open);
    }

    private Vector3 SkyColorAt(int x, int y) =>
        skyColors[y * skyHeight / photo.Height * SkyColumns + x * SkyColumns / photo.Width];

    /// <summary>1 wherever a square with sky in it is near; the edge itself is told by the color.</summary>
    private float SkyAt(int x, int y)
    {
        var column = (x + 0.5f) * SkyColumns / photo.Width - 0.5f;
        var row = (y + 0.5f) * skyHeight / photo.Height - 0.5f;
        var (left, top) = (Math.Max(0, (int)column), Math.Max(0, (int)row));
        var (right, low) = (Math.Min(SkyColumns - 1, left + 1), Math.Min(skyHeight - 1, top + 1));
        var (alongX, alongY) = (Math.Clamp(column - left, 0, 1), Math.Clamp(row - top, 0, 1));
        var upper = float.Lerp(sky[top * SkyColumns + left], sky[top * SkyColumns + right], alongX);
        var lower = float.Lerp(sky[low * SkyColumns + left], sky[low * SkyColumns + right], alongX);
        return Tones.Smooth(0, 0.5f, float.Lerp(upper, lower, alongY));
    }

    /// <summary>Bright, even and joined to the upper edge: the sky, also on the other side of a cable.</summary>
    private static (float[] Sky, Vector3[] Colors, float Brightness) FindSky(PixelImage small)
    {
        var (width, count) = (small.Width, small.Width * small.Height);
        var colors = Enumerable.Range(0, count)
            .Select(i => Tones.Read(small.Pixels, i * PixelImage.BytesPerPixel)).ToArray();
        var brightest = colors.Max(Tones.Brightness);
        // Along a slanting roof, sky turns into wall in steps too small to notice; only even places lead on.
        var isOpen = colors.Select((color, i) => Tones.Brightness(color) > 0.38f * brightest
            && color.Z > 0.85f * color.X
            && Around(i, width, count, 1).All(at => Vector3.Distance(colors[at], color) < EvenSky)).ToArray();
        var found = new float[count];
        var open = new Queue<int>(Enumerable.Range(0, width).Where(i => isOpen[i]));
        foreach (var at in open)
            found[at] = 1;
        while (open.TryDequeue(out var at))
        {
            var column = at % width;
            for (var step = 1; step <= LongestJump; step++)
            {
                if (column >= step)
                    Visit(at - step, colors[at]);
                if (column + step < width)
                    Visit(at + step, colors[at]);
                if (at >= step * width)
                    Visit(at - step * width, colors[at]);
                if (at + step * width < count)
                    Visit(at + step * width, colors[at]);
            }
        }
        var size = found.Count(value => value > 0);
        if (size < count * 0.02)
            return NoSky(small);
        var brightness = colors.Where((_, i) => found[i] > 0).Average(Tones.Brightness);
        return (Widen(found, width), ColorsAround(colors, found, width), brightness);

        void Visit(int at, Vector3 from)
        {
            if (found[at] > 0 || !isOpen[at] || Vector3.Distance(from, colors[at]) >= EvenSky)
                return;
            found[at] = 1;
            open.Enqueue(at);
        }
    }

    private static (float[] Sky, Vector3[] Colors, float Brightness) NoSky(PixelImage small)
    {
        var count = small.Width * small.Height;
        return (new float[count], new Vector3[count], 1);
    }

    /// <summary>
    /// The sky's color in and next to every square of it, as square roots of light, in which steps look even.
    /// </summary>
    private static Vector3[] ColorsAround(Vector3[] colors, float[] found, int width) => colors.Select((_, i) =>
    {
        var near = Around(i, width, found.Length, EdgeReach).Where(at => found[at] > 0).ToList();
        return near.Count == 0 ? Vector3.Zero
            : Vector3.SquareRoot(near.Aggregate(Vector3.Zero, (sum, at) => sum + colors[at]) / near.Count);
    }).ToArray();

    private static IEnumerable<int> Around(int i, int width, int count, int reach)
    {
        for (var down = -reach; down <= reach; down++)
        {
            for (var across = -reach; across <= reach; across++)
            {
                var at = i + down * width + across;
                if (at >= 0 && at < count && Math.Abs(at % width - i % width) <= reach)
                    yield return at;
            }
        }
    }

    /// <summary>A few squares more on every side: the edge itself is then found in the full picture.</summary>
    private static float[] Widen(float[] found, int width) =>
        found.Select((_, i) => Around(i, width, found.Length, EdgeReach).Max(at => found[at])).ToArray();
}
