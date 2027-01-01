#nullable enable
using System.Drawing;
using Clipper2Lib;

namespace OpenNest.Product.Pages.Signs.Drawing;

/// <summary>One picture of a sign or a sheet, in millimeters.</summary>
internal abstract class Scene
{
    public const int NoGlyph = -1;

    /// <summary>What has to be visible when the picture is fitted to the window.</summary>
    public abstract RectD Bounds { get; }

    public virtual Color Background => Theme.Sunken;

    /// <summary>Room kept free around the drawing for dimensions, in pixels.</summary>
    public virtual int Margin => 56;

    /// <summary>One line in the corner of the picture.</summary>
    public virtual string Caption => "";

    /// <param name="selected">The letter that is picked, or <see cref="NoGlyph"/>.</param>
    public abstract void Paint(Graphics graphics, SceneView view, int selected);

    public virtual int GlyphAt(PointD point) => NoGlyph;

    /// <summary>What lies under the mouse, or null.</summary>
    public virtual string? Describe(PointD point) => null;
}
