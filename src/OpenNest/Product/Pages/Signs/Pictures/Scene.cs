#nullable enable
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Clipper2Lib;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Signs;
using ShopRegion = VietnamNest.Shop.Shapes.Region;

namespace OpenNest.Product.Pages.Signs.Pictures;

/// <summary>One picture of a sign or a sheet, in millimeters with Y up.</summary>
internal abstract class Scene
{
    private static readonly ViewShape Nothing = new() { Line = Color.Transparent };

    /// <summary>What has to be visible when the picture is fitted to the window.</summary>
    public abstract RectD Bounds { get; }

    public virtual Color Background => Theme.Surface;

    /// <summary>Room kept free around the drawing for dimensions, in pixels.</summary>
    public virtual int MarginPixels => 40;

    /// <summary>One line under the picture, or empty.</summary>
    public virtual string Caption => "";

    /// <param name="selected">The <see cref="ViewShape.Tag"/> that is picked, or null.</param>
    public abstract void Paint(Graphics graphics, ViewMap map, object? selected);

    /// <summary>What can be clicked. Nothing here is seen: <see cref="Paint"/> draws the picture.</summary>
    public virtual IReadOnlyList<ViewShape> Targets => [];

    /// <summary>Everything to hand to the view: the bounds and the places to click.</summary>
    public IReadOnlyList<ViewShape> Shapes => [Nothing with { Area = BoxOf(Bounds) }, .. Targets];

    /// <summary>A whole letter's box is easier to hit than its strokes.</summary>
    protected static IReadOnlyList<ViewShape> TargetsOf(SignArtwork artwork) => artwork.Glyphs
        .Select((glyph, i) => Nothing with { Area = BoxOf(glyph.Shape.Bounds), Tag = i }).ToList();

    protected static ViewShape Target(ShopRegion area, object tag) => Nothing with { Area = area, Tag = tag };

    protected static RectangleF ToScreen(ViewMap map, RectD box)
    {
        var corner = map.ToScreen(box.left, box.bottom);
        return new RectangleF(corner.X, corner.Y, (float)(box.Width * map.Scale), (float)(box.Height * map.Scale));
    }

    protected static Color Blend(Color color, Color with, double share) => Color.FromArgb(
        (int)(color.R + (with.R - color.R) * share), (int)(color.G + (with.G - color.G) * share),
        (int)(color.B + (with.B - color.B) * share));

    private static ShopRegion BoxOf(RectD box) =>
        ShopRegion.Rectangle(box.left, box.top, System.Math.Max(1, box.Width), System.Math.Max(1, box.Height));
}
