using System.Numerics;
using Clipper2Lib;

namespace VietnamNest.Shop.Mockups;

/// <summary>The color of every point of a sign, by day or at night.</summary>
/// <param name="ambient">At night, what lights things that have no lamp; not used by day.</param>
internal sealed class SignShader(SignSolid solid, SignLook look, WallView view, WallLight light, Vector3 white,
    Vector3 ambient, Sunlight sun)
{
    private const float SunPower = 0.66f;
    private const float FaceGlow = 1.15f;

    private readonly Vector3 eye = ToVector(view.Eye);
    private readonly Homography lens = view.Lens;

    private readonly Vector3 sunward =
        Vector3.Normalize(new Vector3(sun == Sunlight.FromRight ? 0.55f : -0.55f, 0.8f, 1));

    private readonly bool hasSun = sun != Sunlight.Overcast && !light.IsNight;

    /// <summary>Looks from the camera through a pixel.</summary>
    public Vector3 Ray(float x, float y) => ToVector(lens.A * x + lens.B * y + lens.C);

    /// <summary>Where a ray meets the plane this far out of the wall, or null when it never does.</summary>
    public Vector3? Meet(Vector3 ray, double height)
    {
        var far = ((float)height - eye.Z) / ray.Z;
        return far > 0 ? eye + ray * far : null;
    }

    public Vector3 Front(Vector3 ray, int glyph, bool isInset)
    {
        if (Meet(ray, solid.Front) is not { } at)
            return white;
        var surface = look.Rim is { } rim && !isInset ? rim.Surface : look.Face;
        var inside = light.InsideAt(at.X, at.Y);
        if (light.Lighting == Signs.Lighting.Front && (look.Rim is null || isInset))
        {
            // The camera takes the brightest part, away from the edge, a little toward white.
            var middle = Tones.Smooth(0.45f, 1, inside);
            return light.LampColor * (FaceGlow * (0.72f + 0.28f * middle)) + new Vector3(0.07f * middle);
        }
        var turn = light.TurnAt(at.X, at.Y);
        var wave = Wave(surface.Finish, at, glyph);
        var normal = Vector3.Normalize(new Vector3(turn.X * 0.55f + wave.X, turn.Y * 0.55f + wave.Y, 1));
        return Shade(surface, normal, at, ray, 1, hasSun ? 1 : 0);
    }

    public Vector3 Panel(Vector3 ray)
    {
        if (Meet(ray, solid.PanelFront) is not { } at || look.Panel is not { } surface)
            return white;
        var box = solid.Panel!.Value;
        var edge = Math.Min(Math.Min(at.X - (float)box.left, (float)box.right - at.X),
            Math.Min(at.Y - (float)box.top, (float)box.bottom - at.Y));
        var color = Shade(surface, Vector3.UnitZ, at, ray, 1, hasSun ? 1 : 0)
            * (1 - light.ShadeOnPanel(at.X, at.Y)) * (0.86f + 0.14f * Tones.Smooth(0, 5, edge));
        return color + surface.Color.Linear * light.GlowAt(at.X, at.Y);
    }

    public Vector3 Side(Vector3 ray, SideWall wall)
    {
        var (a, b) = (ToVector(wall.A), ToVector(wall.B));
        var along = b - a;
        var flat = new Vector2(along.Y, -along.X);
        var far = Vector2.Dot(flat, a - new Vector2(eye.X, eye.Y)) / Vector2.Dot(flat, new Vector2(ray.X, ray.Y));
        var at = eye + ray * far;
        var share = Math.Clamp(Vector2.Dot(new Vector2(at.X, at.Y) - a, along) / along.LengthSquared(), 0, 1);
        var normal = new Vector3(Vector2.Normalize(Vector2.Lerp(wall.NormalA, wall.NormalB, share)), 0);
        var height = Math.Clamp((at.Z - (float)wall.Low) / (float)(wall.High - wall.Low), 0, 1);
        var isPanel = wall.Low < solid.PanelFront;
        var isFaceEdge = !isPanel && look.FaceEdgeMm > 0 && wall.High - at.Z < look.FaceEdgeMm;
        if (isFaceEdge && light.Lighting == Signs.Lighting.Front)
            return light.LampColor * 0.75f;
        var surface = isPanel ? look.Panel ?? look.Side : isFaceEdge ? look.Face : look.Side;
        // Less sky is seen from close to the wall.
        var color = Shade(surface, normal, at, ray, 0.55f + 0.45f * MathF.Sqrt(height), hasSun ? 1 : 0);
        return isPanel ? color : color + surface.Color.Linear * SideGlow(at, normal, height);
    }

    /// <summary>The lit wall shines back on the sides, most at their foot.</summary>
    private Vector3 SideGlow(Vector3 at, Vector3 normal, float height)
    {
        if (light.Lighting == Signs.Lighting.None)
            return Vector3.Zero;
        var around = light.GlowAt(at.X + normal.X * 12, at.Y + normal.Y * 12);
        return around * (0.75f * (1 - 0.8f * height));
    }

    /// <param name="open">How much of the sky reaches the place.</param>
    private Vector3 Shade(Surface surface, Vector3 normal, Vector3 at, Vector3 ray, float open, float sunShare)
    {
        var toward = Vector3.Normalize(ray);
        var bounce = Vector3.Reflect(toward, normal);
        var facing = Math.Clamp(-Vector3.Dot(toward, normal), 0, 1);
        var color = surface.Color.Linear;
        var direct = hasSun ? SunPower * sunShare * Math.Max(0, Vector3.Dot(normal, sunward)) : 0;
        var around = (hasSun ? 0.58f : 0.98f) * (0.78f + 0.34f * normal.Y + 0.22f * Math.Max(0, normal.Z)) * open;
        var dull = color * (direct + around);
        var (gloss, share) = surface.Finish switch
        {
            Finish.Brushed => (Metal(color, 0.45f) * Street(bounce, 0.55f) * Hairline(at, normal) * 1.12f, 0.8f),
            Finish.Mirror => (Metal(color, 0.85f) * Street(bounce, 0.06f) * 1.08f, 0.93f),
            Finish.Glossy => (Street(bounce, 0.04f), 0.035f + 0.5f * MathF.Pow(1 - facing, 5)),
            Finish.Painted => (Street(bounce, 0.4f), 0.03f + 0.25f * MathF.Pow(1 - facing, 5)),
            _ => (Vector3.Zero, 0),
        };
        if (!light.IsNight)
            return (Vector3.Lerp(dull, gloss * (0.5f + 0.5f * open), share) + Spark(surface.Finish, bounce)) * white;
        return Vector3.Lerp(dull * ambient, gloss * open, share);
    }

    /// <summary>Metal colors what it mirrors, weaker than its own color looks.</summary>
    private static Vector3 Metal(Vector3 color, float strength)
    {
        var strongest = Math.Max(color.X, Math.Max(color.Y, color.Z));
        return Vector3.Lerp(Vector3.One, color / Math.Max(strongest, 0.01f), strength)
            * (0.45f + 0.55f * MathF.Sqrt(strongest));
    }

    /// <summary>The sun itself in a shiny surface.</summary>
    private Vector3 Spark(Finish finish, Vector3 bounce)
    {
        if (!hasSun || finish == Finish.Matte)
            return Vector3.Zero;
        var (power, strength) = finish switch
        {
            Finish.Mirror => (220, 2.2f),
            Finish.Brushed => (14, 0.30f),
            Finish.Glossy => (90, 0.5f),
            _ => (24, 0.10f),
        };
        return new Vector3(1, 0.96f, 0.9f)
            * (strength * MathF.Pow(Math.Max(0, Vector3.Dot(bounce, sunward)), power));
    }

    /// <summary>What a mirror on the wall sees: sky above, houses across the street, the road below.</summary>
    private Vector3 Street(Vector3 direction, float blur)
    {
        var up = direction.Y;
        var skyline = 0.10f + 0.09f * Noise.Smooth(direction.X * 7 + 40, 3) + 0.05f * Noise.Smooth(direction.X * 23, 9);
        var (sky, houses, road) = light.IsNight
            ? (Vector3.Lerp(new(0.035f, 0.035f, 0.055f), new(0.012f, 0.018f, 0.04f), Tones.Smooth(0.1f, 0.8f, up)),
                new Vector3(0.26f, 0.17f, 0.09f) * (0.35f + 1.3f * Noise.Smooth(direction.X * 11, 5)),
                new Vector3(0.10f, 0.08f, 0.06f))
            : (Vector3.Lerp(new(1, 1, 1), new(0.50f, 0.66f, 0.92f), Tones.Smooth(0.15f, 0.95f, up)),
                new Vector3(0.30f, 0.27f, 0.25f) * (0.7f + 0.7f * Noise.Smooth(direction.X * 13, 5)),
                new Vector3(0.38f, 0.36f, 0.34f));
        var width = 0.015f + blur * 0.6f;
        var above = Vector3.Lerp(houses, sky, Tones.Smooth(skyline - width, skyline + width, up));
        return Vector3.Lerp(road, above, Tones.Smooth(-0.06f - width, -0.06f + width, up));
    }

    /// <summary>Polished sheet is never quite flat, which is what makes it look like metal.</summary>
    private static Vector2 Wave(Finish finish, Vector3 at, int glyph)
    {
        var strength = finish switch { Finish.Mirror => 0.16f, Finish.Brushed => 0.09f, _ => 0 };
        if (strength == 0)
            return Vector2.Zero;
        var (x, y) = (at.X / 420 + glyph * 3.7f + 50, at.Y / 260 + glyph * 1.9f + 50);
        return new Vector2(Noise.Smooth(x, y) - 0.5f, (Noise.Smooth(x + 31, y + 17) - 0.55f) * 1.5f) * strength;
    }

    private float Hairline(Vector3 at, Vector3 normal)
    {
        // Seen from the street, many hairs share a pixel; what is left are faint streaks.
        var fine = Noise.Smooth(at.X / 160, at.Y / (float)Math.Max(1.2, light.EdgeMm));
        var wide = Noise.Smooth(at.X / 260 + 9, at.Y / 2400 + 4);
        return normal.Z < 0.5f ? 1 : 0.86f + 0.10f * fine + 0.16f * wide;
    }

    private static Vector3 ToVector(Triple v) => new((float)v.X, (float)v.Y, (float)v.Z);

    private static Vector2 ToVector(PointD p) => new((float)p.x, (float)p.y);
}
