using System.Numerics;

namespace VietnamNest.Shop.Mockups;

/// <summary>A color as screens and files count it, 0 to 255.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    /// <summary>In amounts of light, which add up and shade the way real light does.</summary>
    internal Vector3 Linear => new(Tones.ToLinear[R], Tones.ToLinear[G], Tones.ToLinear[B]);
}

/// <summary>Between the bytes of a picture and amounts of light (red, green, blue; 1 is white).</summary>
internal static class Tones
{
    private const int Steps = 4096;

    public static readonly Vector3 Weights = new(0.2126f, 0.7152f, 0.0722f);

    public static readonly float[] ToLinear = Enumerable.Range(0, 256).Select(value =>
    {
        var share = value / 255.0;
        return (float)(share <= 0.04045 ? share / 12.92 : Math.Pow((share + 0.055) / 1.055, 2.4));
    }).ToArray();

    // Looked up by the square root, so that dark tones get as many steps as bright ones.
    private static readonly byte[] ToByte = Enumerable.Range(0, Steps).Select(i =>
    {
        var light = Math.Pow(i / (Steps - 1.0), 2);
        var share = light <= 0.0031308 ? light * 12.92 : 1.055 * Math.Pow(light, 1 / 2.4) - 0.055;
        return (byte)Math.Round(share * 255);
    }).ToArray();

    public static float Brightness(Vector3 light) => Vector3.Dot(light, Weights);

    public static Vector3 Read(byte[] pixels, int at) =>
        new(ToLinear[pixels[at + 2]], ToLinear[pixels[at + 1]], ToLinear[pixels[at]]);

    public static void Write(byte[] pixels, int at, Vector3 light)
    {
        var root = Vector3.SquareRoot(Vector3.Clamp(light, Vector3.Zero, Vector3.One)) * (Steps - 1);
        pixels[at] = ToByte[(int)(root.Z + 0.5f)];
        pixels[at + 1] = ToByte[(int)(root.Y + 0.5f)];
        pixels[at + 2] = ToByte[(int)(root.X + 0.5f)];
        pixels[at + 3] = 255;
    }

    /// <summary>Lets light above white fade into white slowly, as a camera does.</summary>
    public static Vector3 SoftClip(Vector3 light) => new(SoftClip(light.X), SoftClip(light.Y), SoftClip(light.Z));

    public static float Smooth(float from, float to, float value)
    {
        var share = Math.Clamp((value - from) / (to - from), 0, 1);
        return share * share * (3 - 2 * share);
    }

    private static float SoftClip(float light)
    {
        const float knee = 0.65f;
        return light <= knee ? light : knee + (1 - knee) * (1 - MathF.Exp(-(light - knee) / (1 - knee)));
    }
}
