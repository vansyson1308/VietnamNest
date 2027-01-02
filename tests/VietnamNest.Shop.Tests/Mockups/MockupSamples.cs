using VietnamNest.Shop.Mockups;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Tests.Signs;

namespace VietnamNest.Shop.Tests.Mockups;

internal static class MockupSamples
{
    public static readonly Rgb Red = new(206, 32, 41);
    public static readonly Rgb Gray = new(222, 226, 230);

    /// <summary>Where signs hang on the street: between the slab over the door and the ledge.</summary>
    public static SignMockup On(StreetPhoto photo, double? focal35Mm = 26) => new()
    {
        Photo = "000000000000000000000000.jpg",
        PhotoWidth = photo.Width,
        PhotoHeight = photo.Height,
        Focal35Mm = focal35Mm,
        Frame = photo.FrameOf(200, 3100, 4300, 4400),
        // The roller door, which everybody can measure.
        Ruler = new KnownLength(photo.Project(420, 3100), photo.Project(4080, 3100), 3660),
    };

    public static SignBuild Build(string kind, double height, params (string Text, Region Shape)[] letters) =>
        SignBuilder.Build(SignSamples.Spec(kind), SignSamples.Row(height, letters), SignSamples.Prices);

    public static SignBuild Word(string kind, double height = 500) => Build(kind, height, ("L", SignSamples.L(height)),
        ("O", SignSamples.O(height)), ("A", SignSamples.A(height)), ("S", SignSamples.S(height)));

    public static SignLook LookOf(SignBuild build, Rgb? face = null) =>
        SignLook.Of(build, SignSamples.Prices, face ?? Red, Gray);

    public static PixelImage Plain(int width, int height, Rgb color)
    {
        var image = new PixelImage(width, height);
        for (var i = 0; i < image.Pixels.Length; i += 4)
        {
            (image.Pixels[i], image.Pixels[i + 1], image.Pixels[i + 2], image.Pixels[i + 3]) =
                (color.B, color.G, color.R, 255);
        }
        return image;
    }

    public static Rgb At(PixelImage image, PixelPoint at)
    {
        var i = ((int)at.Y * image.Width + (int)at.X) * 4;
        return new Rgb(image.Pixels[i + 2], image.Pixels[i + 1], image.Pixels[i]);
    }

    public static double Brightness(Rgb color) => 0.3 * color.R + 0.59 * color.G + 0.11 * color.B;
}
