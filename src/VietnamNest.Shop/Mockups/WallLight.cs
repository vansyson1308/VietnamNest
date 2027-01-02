using System.Numerics;
using Clipper2Lib;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Mockups;

/// <summary>What a sign does to the light around it: its shade by day, its glow on the wall by night.</summary>
internal sealed class WallLight
{
    private const int MostCells = 1500;

    // Down and a little to the side for each millimeter a thing stands out.
    private const double ShadeAcross = 0.55;
    private const double ShadeDown = 0.8;
    private const double OvercastDown = 0.3;

    // Light thrown back spreads from where the LEDs sit, some way inside the letter.
    private const double LedsInsideMm = 22;
    private const double HaloPower = 3.4;

    // The little light that leaves a lit letter through its sides.
    private const double SpillPower = 0.22;

    private static readonly Vector3 WarmWhite = new(1, 0.80f, 0.50f);
    private static readonly Vector3 NeutralWhite = new(1, 0.95f, 0.86f);

    private readonly WallRaster shade;
    private readonly WallRaster? panelShade;
    private readonly WallRaster? glow;
    private readonly WallRaster edges;

    public WallLight(SignSolid solid, SignLook look, SignMockup mockup, double pixelsPerMm)
    {
        IsNight = mockup.IsNight;
        Lighting = IsNight ? look.Lighting : Lighting.None;
        LampColor = Lighting == Lighting.Halo ? WarmWhite : LitColorOf(look.Face.Color);
        var depth = Math.Max(solid.Front, 1);
        var reach = Lighting == Lighting.None ? 0 : 3 * 4 * LampDistance(solid);
        var area = Grow(solid.Bounds, Math.Max(2.5 * depth, reach) + 30);
        var cell = Math.Max(Math.Max(area.Width, area.Height) / MostCells, 0.6 / pixelsPerMm);
        var letters = WallRaster.Cover(area, cell, solid.Fronts);
        Area = area;
        var panel = solid.Panel is { } box ? WallRaster.Cover(area, cell, [[box.AsPath()]]) : null;
        // At night only the closeness of things keeps light away.
        var sun = IsNight ? Sunlight.Overcast : mockup.Sun;
        shade = ShadeOf(letters, solid.Back, solid.Front, sun);
        if (panel is not null)
        {
            if (solid.Front > solid.PanelFront)
                panelShade = ShadeOf(letters, solid.Back - solid.PanelFront, solid.Front - solid.PanelFront, sun);
            shade = shade.Larger(ShadeOf(panel, 0, solid.PanelFront, sun));
        }
        if (Lighting != Lighting.None && solid.Front > solid.PanelFront)
            glow = Spread(letters, LampDistance(solid), Lighting == Lighting.Halo ? HaloPower : SpillPower);
        EdgeMm = Math.Max(2.2, 1.1 / pixelsPerMm);
        var fine = Grow(solid.Bounds, 4 * EdgeMm);
        var fineCell = Math.Max(EdgeMm / 2, Math.Max(fine.Width, fine.Height) / (2.5 * MostCells));
        edges = WallRaster.Cover(fine, fineCell, solid.Fronts).Blur(EdgeMm);
    }

    public bool IsNight { get; }

    /// <summary>None by day, when the lamps are off.</summary>
    public Lighting Lighting { get; }

    /// <summary>Of the letters' own light; its strongest part is 1.</summary>
    public Vector3 LampColor { get; }

    /// <summary>The part of the wall that is any different with the sign on it.</summary>
    public RectD Area { get; }

    /// <summary>How wide the turned edge of a front is.</summary>
    public double EdgeMm { get; }

    public float ShadeOnWall(float x, float y) => shade.At(x, y);

    public float ShadeOnPanel(float x, float y) => panelShade?.At(x, y) ?? 0;

    public Vector3 GlowAt(float x, float y) => glow is null ? Vector3.Zero : LampColor * glow.At(x, y);

    /// <summary>1 well inside a front, a half at its edge.</summary>
    public float InsideAt(float x, float y) => edges.At(x, y);

    /// <summary>Which way a front's edge turns, as a share of the full turn; zero away from the edge.</summary>
    public Vector2 TurnAt(float x, float y)
    {
        var step = (float)EdgeMm / 2;
        var turn = new Vector2(edges.At(x - step, y) - edges.At(x + step, y),
            edges.At(x, y - step) - edges.At(x, y + step));
        return turn * 2.5f;
    }

    private static double LampDistance(SignSolid solid) => solid.Back - solid.PanelFront > 0
        ? solid.Back - solid.PanelFront + LedsInsideMm
        : Math.Max(15, (solid.Front - solid.Back) * 0.6);

    private static RectD Grow(RectD box, double by) =>
        new(box.left - by, box.top - by, box.right + by, box.bottom + by);

    private static WallRaster ShadeOf(WallRaster shape, double from, double to, Sunlight sun)
    {
        var depth = Math.Max(1, to);
        // Close under a thing it is darker in any light.
        var near = shape.Blur(depth * 0.45 + 3).Times(0.34f);
        if (sun == Sunlight.Overcast)
            return shape.Shade(from, to, 0, -OvercastDown).Blur(depth * 0.35 + 3).Times(0.38f).Plus(near.Times(0.7f));
        var across = sun == Sunlight.FromLeft ? ShadeAcross : -ShadeAcross;
        var hard = shape.Shade(from, to, across, -ShadeDown).Blur(depth * 0.05 + 1.5).Times(0.52f);
        return hard.Plus(near.Times(0.55f));
    }

    /// <summary>
    /// How much of a lamp's light lands where, for a flat lamp this far from the wall: three bell curves that
    /// together follow the true fall of light with distance.
    /// </summary>
    private static WallRaster Spread(WallRaster lamps, double distance, double power) =>
        lamps.Blur(0.7 * distance).Times((float)(0.5 * power))
            .Plus(lamps.Blur(1.6 * distance).Times((float)(0.3 * power)))
            .Plus(lamps.Blur(4 * distance).Times((float)(0.2 * power)));

    private static Vector3 LitColorOf(Rgb face)
    {
        var color = face.Linear;
        var strongest = Math.Max(color.X, Math.Max(color.Y, color.Z));
        var weakest = Math.Min(color.X, Math.Min(color.Y, color.Z));
        if (strongest < 0.05f || weakest > 0.75f * strongest)
            return NeutralWhite * Math.Clamp(strongest * 1.1f, 0.15f, 1);
        return color / strongest;
    }
}
