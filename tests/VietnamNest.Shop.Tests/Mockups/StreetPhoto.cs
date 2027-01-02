using System.Numerics;
using VietnamNest.Shop.Mockups;

namespace VietnamNest.Shop.Tests.Mockups;

/// <summary>
/// A made-up street with a shop front, photographed by a camera whose place and lens are known, so that every
/// point of the picture can be checked. Millimeters from the foot of the shop's left corner: X to the right,
/// Y up, Z toward the street.
/// </summary>
internal sealed class StreetPhoto
{
    private const float ShopWidth = 4500;
    private const float ShopHeight = 9800;
    private const int SamplesAcross = 2;

    private const float CableAway = 2200;
    private const float LowCable = 3200;

    private static readonly Vector3 Sun = Vector3.Normalize(new Vector3(-0.55f, 0.9f, 1));
    private static readonly Vector3 Plaster = new(0.72f, 0.66f, 0.53f);
    private static readonly Vector3 Concrete = new(0.52f, 0.51f, 0.48f);
    private static readonly Vector3 White = new(0.82f, 0.82f, 0.79f);
    private static readonly Vector3 Steel = new(0.10f, 0.11f, 0.12f);

    private static readonly Block[] Blocks =
    [
        // The slab over the door, the ledge over the sign, the balcony and its rail.
        new(new(-60, 2900, 0), new(4560, 3040, 650), Concrete), new(new(-60, 4420, 0), new(4560, 4560, 260), White),
        new(new(300, 5350, 0), new(4200, 5500, 900), White), new(new(300, 6330, 850), new(4200, 6390, 900), Steel),
        new(new(300, 5500, 850), new(340, 6330, 900), Steel), new(new(4160, 5500, 850), new(4200, 6330, 900), Steel),
        // Pillars, the step, and the houses beside, one of them a little forward.
        new(new(0, 0, 0), new(420, 2900, 90), White), new(new(4080, 0, 0), new(4500, 2900, 90), White),
        new(new(200, 0, 0), new(4300, 160, 900), Concrete),
        new(new(4500, 0, -4000), new(9800, 7600, 260), new(0.50f, 0.60f, 0.60f)),
        new(new(-5600, 0, -4000), new(0, 8300, 0), new(0.62f, 0.40f, 0.30f)),
        // A parked box of a fridge and a table.
        new(new(3350, 160, 250), new(3900, 1900, 800), new(0.10f, 0.28f, 0.50f)),
    ];

    private readonly double focal;
    private PixelImage? taken;
    private readonly Matrix4x4 turn;

    /// <param name="yaw">Degrees the camera looks to the right of straight at the wall.</param>
    /// <param name="pitch">Degrees it looks up.</param>
    public StreetPhoto(int width, int height, Vector3 eye, double yaw, double pitch, double roll = 0,
        double focal35Mm = 26)
    {
        (Width, Height, Eye, Focal35Mm) = (width, height, eye, focal35Mm);
        focal = focal35Mm / 43.27 * Math.Sqrt((double)width * width + (double)height * height);
        turn = Matrix4x4.CreateRotationZ(Radians(roll)) * Matrix4x4.CreateRotationX(Radians(pitch))
            * Matrix4x4.CreateRotationY(Radians(-yaw));

        static float Radians(double degrees) => (float)(degrees * Math.PI / 180);
    }

    public int Width { get; }
    public int Height { get; }
    public Vector3 Eye { get; }
    public double Focal35Mm { get; }

    /// <summary>A phone held by someone standing across the road and to the left.</summary>
    public static StreetPhoto Usual(int width = 2016, int height = 1512) =>
        new(width, height, new Vector3(-900, 1600, 8600), 19, 14);

    /// <summary>Where a point is on the photo, worked out the way a camera does, without any homography.</summary>
    public PixelPoint Project(double x, double y, double z = 0)
    {
        var seen = Vector3.TransformNormal(new Vector3((float)x, (float)y, (float)z) - Eye, Matrix4x4.Transpose(turn));
        return new PixelPoint(Width / 2.0 + focal * seen.X / -seen.Z, Height / 2.0 - focal * seen.Y / -seen.Z);
    }

    public WallFrame FrameOf(double left, double bottom, double right, double top) =>
        new(Project(left, top), Project(right, top), Project(right, bottom), Project(left, bottom));

    /// <summary>A point of the lower cable on the photo, at this distance along the street.</summary>
    public PixelPoint CableAt(double x) => Project(x, LowCable + Sag((float)x), CableAway);

    /// <summary>Takes a while the first time.</summary>
    public PixelImage Take()
    {
        lock (Blocks)
            return taken ??= Expose();
    }

    private PixelImage Expose()
    {
        var image = new PixelImage(Width, Height);
        Parallel.For(0, Height, y =>
        {
            for (var x = 0; x < Width; x++)
            {
                var sum = Vector3.Zero;
                for (var i = 0; i < SamplesAcross * SamplesAcross; i++)
                {
                    sum += LightFrom(Direction(x + (i % SamplesAcross + 0.5) / SamplesAcross,
                        y + (i / SamplesAcross + 0.5) / SamplesAcross), y * Width + x);
                }
                Write(image, x, y, sum / (SamplesAcross * SamplesAcross));
            }
        });
        return image;
    }

    private Vector3 Direction(double x, double y) => Vector3.Normalize(Vector3.TransformNormal(
        new Vector3((float)((x - Width / 2.0) / focal), (float)((Height / 2.0 - y) / focal), -1), turn));

    private Vector3 LightFrom(Vector3 ray, int seed)
    {
        if (CrossesCable(ray))
            return new Vector3(0.035f);
        var (far, normal, color) = Nearest(ray);
        if (float.IsInfinity(far))
            return Sky(ray);
        var at = Eye + ray * far;
        var toSun = Vector3.Dot(normal, Sun);
        var isLit = toSun > 0 && float.IsInfinity(Nearest(at + normal * 2, Sun));
        var open = 0.75f + 0.25f * normal.Y;
        // Under slabs and in corners less of the sky is seen.
        for (var i = 1; i <= 3; i++)
        {
            var toward = Vector3.Normalize(normal + new Vector3(0.5f * (i - 2), 0.7f, 0.1f));
            if (Nearest(at + normal * 2, toward) < 1800)
                open -= 0.14f;
        }
        var stain = 0.90f + 0.10f * Cloud((at.X + at.Z) / 620, at.Y / 900) + 0.03f * Cloud(at.X / 90, at.Y / 160);
        var light = open * new Vector3(0.50f, 0.53f, 0.58f);
        if (isLit)
            light += toSun * new Vector3(0.78f, 0.74f, 0.66f);
        return color * light * stain * (1 + 0.02f * (Chance(seed, 3) - 0.5f));
    }

    private (float Far, Vector3 Normal, Vector3 Color) Nearest(Vector3 ray)
    {
        var (far, normal, color) = (float.PositiveInfinity, Vector3.Zero, Vector3.Zero);
        if (ray.Y < 0)
        {
            far = -Eye.Y / ray.Y;
            var at = Eye + ray * far;
            (normal, color) = (Vector3.UnitY, GroundColor(at));
        }
        var toWall = -Eye.Z / ray.Z;
        var onWall = Eye + ray * toWall;
        if (toWall > 0 && toWall < far && onWall.X is > 0 and < ShopWidth && onWall.Y is > 0 and < ShopHeight)
            (far, normal, color) = (toWall, Vector3.UnitZ, ShopColor(onWall.X, onWall.Y));
        foreach (var block in Blocks)
        {
            if (block.Meet(Eye, ray) is not { } hit || hit.Far >= far)
                continue;
            (far, normal) = hit;
            var at = Eye + ray * far;
            color = block.Color * (block.Max.Y > 7000 ? HouseShade(at, normal, block.Max.X < 1) : 1);
        }
        return (far, normal, color);
    }

    /// <summary>How far something is from a point in the scene; infinite when nothing is there.</summary>
    private static float Nearest(Vector3 from, Vector3 ray)
    {
        var nearest = float.PositiveInfinity;
        foreach (var block in Blocks)
        {
            if (block.Meet(from, ray) is { } hit)
                nearest = Math.Min(nearest, hit.Far);
        }
        return nearest;
    }

    private static Vector3 ShopColor(float x, float y)
    {
        // A roller door with its slats, two windows with frames, plain plaster elsewhere.
        if (x is > 420 and < 4080 && y < 2900)
            return new Vector3(0.36f, 0.40f, 0.42f) * (0.72f + 0.28f * MathF.Abs(MathF.Sin(y * MathF.PI / 95)));
        if (y is > 5900 and < 8300 && (x is > 750 and < 1950 || x is > 2550 and < 3750))
        {
            var (inX, inY) = ((x - (x < 2200 ? 750 : 2550)) / 1200, (y - 5900) / 2400);
            var isFrame = inX is < 0.05f or > 0.95f or (> 0.475f and < 0.525f) || inY is < 0.03f or > 0.97f;
            return isFrame ? White : new Vector3(0.07f, 0.10f, 0.13f) + new Vector3(0.10f, 0.13f, 0.16f) * inY;
        }
        return Plaster;
    }

    private static float HouseShade(Vector3 at, Vector3 normal, bool isBrick)
    {
        var (x, y) = (normal.X == 0 ? at.X : at.Z, at.Y);
        if (isBrick)
        {
            var row = (int)MathF.Floor(y / 75);
            var along = x / 230 + row % 2 * 0.5f;
            var isJoint = y / 75 - row < 0.14f || along - MathF.Floor(along) < 0.05f;
            return isJoint ? 1.25f : 0.82f + 0.36f * Chance((int)MathF.Floor(along), row);
        }
        return y % 3300 is > 900 and < 2500 && MathF.Abs(x % 1900) is > 500 and < 1500 ? 0.22f : 1;
    }

    private static Vector3 GroundColor(Vector3 at)
    {
        if (at.Z > 2600)
            return new Vector3(0.20f, 0.20f, 0.21f) * (0.85f + 0.3f * Chance((int)at.X / 9, (int)at.Z / 9));
        var isJoint = MathF.Abs(at.X % 400) < 10 || at.Z % 400 < 10;
        return isJoint ? new Vector3(0.24f) : new Vector3(0.46f, 0.42f, 0.38f);
    }

    private static Vector3 Sky(Vector3 ray)
    {
        var cloud = 0.5f + 0.5f * MathF.Sin(ray.X * 5 + 2 * MathF.Sin(ray.Y * 6));
        return Vector3.Lerp(new(0.80f, 0.86f, 0.93f), new(0.36f, 0.56f, 0.86f), Math.Clamp(ray.Y * 1.3f, 0, 1))
            * (0.94f + 0.10f * cloud);
    }

    /// <summary>Two hanging cables 2.2 m in front of the wall, the way they cross most Vietnamese fronts.</summary>
    private bool CrossesCable(Vector3 ray)
    {
        var far = (CableAway - Eye.Z) / ray.Z;
        var at = Eye + ray * far;
        return far > 0 && (IsOn(LowCable, 14) || IsOn(LowCable + 140, 9));

        bool IsOn(float height, float half) =>
            MathF.Abs(at.Y - height - Sag(at.X)) < half;
    }

    private static float Sag(float x) => MathF.Pow((x - 2000) / 5200, 2) * 420;

    private static void Write(PixelImage image, int x, int y, Vector3 light)
    {
        var i = (y * image.Width + x) * PixelImage.BytesPerPixel;
        (image.Pixels[i], image.Pixels[i + 1], image.Pixels[i + 2], image.Pixels[i + 3]) =
            (ToByte(light.Z), ToByte(light.Y), ToByte(light.X), 255);

        static byte ToByte(float value) => (byte)Math.Round(255 * Math.Pow(Math.Clamp(value, 0, 1), 1 / 2.2));
    }

    private static float Chance(int x, int y)
    {
        var mixed = (uint)(x * 73856093) ^ (uint)(y * 19349663);
        mixed = (mixed ^ (mixed >> 15)) * 2246822519u;
        return ((mixed >> 8) & 0xFFFF) / 65535f;
    }

    /// <summary>Like <see cref="Chance"/>, but changing smoothly.</summary>
    private static float Cloud(float x, float y)
    {
        var (left, low) = ((int)MathF.Floor(x), (int)MathF.Floor(y));
        var (right, high) = (Ease(x - left), Ease(y - low));
        return float.Lerp(float.Lerp(Chance(left, low), Chance(left + 1, low), right),
            float.Lerp(Chance(left, low + 1), Chance(left + 1, low + 1), right), high);

        static float Ease(float share) => share * share * (3 - 2 * share);
    }

    private sealed record Block(Vector3 Min, Vector3 Max, Vector3 Color)
    {
        public (float Far, Vector3 Normal)? Meet(Vector3 from, Vector3 ray)
        {
            var (a, b) = ((Min - from) / ray, (Max - from) / ray);
            var (near, far) = (Vector3.Min(a, b), Vector3.Max(a, b));
            var enter = Math.Max(near.X, Math.Max(near.Y, near.Z));
            if (enter <= 0 || enter > Math.Min(far.X, Math.Min(far.Y, far.Z)))
                return null;
            var normal = enter == near.X ? Vector3.UnitX * -MathF.Sign(ray.X)
                : enter == near.Y ? Vector3.UnitY * -MathF.Sign(ray.Y) : Vector3.UnitZ * -MathF.Sign(ray.Z);
            return (enter, normal);
        }
    }
}
