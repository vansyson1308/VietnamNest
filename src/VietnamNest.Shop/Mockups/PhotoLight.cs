using System.Numerics;

namespace VietnamNest.Shop.Mockups;

/// <summary>How bright a photo is, so that a sign put on it looks as if it stood in the same light.</summary>
internal sealed class PhotoLight
{
    private const int Samples = 160;
    private const float PaperWhite = 0.82f;

    private PhotoLight(Vector3 white, float average) => (White, Average) = (white, average);

    /// <summary>What a white surface on the wall looks like on the photo.</summary>
    public Vector3 White { get; }

    /// <summary>Of the whole photo.</summary>
    public float Average { get; }

    /// <summary>True when it was taken in the dark, where nothing has to be made darker.</summary>
    public bool IsNight => Average < 0.06f;

    public static PhotoLight Measure(PixelImage photo, WallFrame frame)
    {
        var corners = frame.Corners();
        var (left, right) = (corners.Min(p => p.X), corners.Max(p => p.X));
        var (top, bottom) = (corners.Min(p => p.Y), corners.Max(p => p.Y));
        var all = Read(photo, 0, 0, photo.Width, photo.Height);
        var near = Read(photo, left, top, right, bottom);
        if (near.Count == 0)
            near = all;
        // A dark wall in the sun must not make the sign dark, so the whole street counts as well.
        var bright = 0.45f * BrightnessAt(near, 0.9) + 0.55f * BrightnessAt(all, 0.9);
        var level = Math.Clamp(bright / PaperWhite, 0.3f, 1.02f);
        return new PhotoLight(TintOf(all) * level, all.Average(Tones.Brightness));
    }

    private static List<Vector3> Read(PixelImage photo, double left, double top, double right, double bottom)
    {
        var found = new List<Vector3>();
        for (var i = 0; i < Samples * Samples; i++)
        {
            var x = (int)(left + (right - left) * (i % Samples + 0.5) / Samples);
            var y = (int)(top + (bottom - top) * (i / Samples + 0.5) / Samples);
            if (x >= 0 && y >= 0 && x < photo.Width && y < photo.Height)
                found.Add(Tones.Read(photo.Pixels, photo.At(x, y)));
        }
        return found;
    }

    private static float BrightnessAt(List<Vector3> colors, double share) =>
        colors.Select(Tones.Brightness).Order().ElementAt((int)(share * (colors.Count - 1)));

    /// <summary>The color of the light, from the average of everything in it, taken only part of the way.</summary>
    private static Vector3 TintOf(List<Vector3> colors)
    {
        var sum = colors.Aggregate(Vector3.Zero, (total, color) => total + color);
        var brightness = Tones.Brightness(sum);
        return brightness <= 0 ? Vector3.One
            : Vector3.Clamp(Vector3.Lerp(Vector3.One, sum / brightness, 0.2f), new Vector3(0.85f), new Vector3(1.15f));
    }
}
