using System.Numerics;
using Clipper2Lib;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Mockups;

/// <summary>One flat piece of a side: from corner to corner along the letter's edge.</summary>
/// <param name="NormalA">Out of the material at A; differs from the one at B where the edge is round.</param>
/// <param name="Low">How far out of the wall it starts, in millimeters.</param>
internal readonly record struct SideWall(PointD A, PointD B, Vector2 NormalA, Vector2 NormalB, double Low,
    double High);

/// <summary>A sign put in its place on the wall, at its true size, in the wall's millimeters.</summary>
internal sealed class SignSolid
{
    /// <summary>A panel stands on a frame, a lit one holds the LEDs.</summary>
    private const double FramedPanelMm = 30;
    private const double LitPanelMm = 90;

    // A bend sharper than this is a corner and keeps its edge.
    private const double RoundCosine = 0.8;

    /// <summary>The front of every letter.</summary>
    public required IReadOnlyList<PathsD> Fronts { get; init; }

    /// <summary>The acrylic inside each letter's metal ring; empty without a ring.</summary>
    public required IReadOnlyList<PathsD> Insets { get; init; }

    public required IReadOnlyList<SideWall> Sides { get; init; }
    public required IReadOnlyList<SideWall> PanelSides { get; init; }
    public RectD? Panel { get; init; }

    /// <summary>How far the panel's front is out of the wall; zero without one.</summary>
    public double PanelFront { get; init; }

    /// <summary>How far the letters' backs and fronts are out of the wall.</summary>
    public double Back { get; init; }
    public double Front { get; init; }

    /// <summary>Everything, in millimeters on the wall.</summary>
    public RectD Bounds { get; init; }

    /// <param name="toleranceMm">How far outlines may be off, which is what nobody can see at this size.</param>
    public static SignSolid Place(SignBuild build, SignLook look, SignMockup mockup, WallView view,
        double toleranceMm)
    {
        var letters = Clipper.GetBounds(new PathsD(build.Artwork.Glyphs.SelectMany(glyph => glyph.Shape.Paths)));
        var place = new Placement(mockup.Scale, mockup.CenterX * view.WidthMm - letters.MidPoint().x * mockup.Scale,
            mockup.CenterY * view.HeightMm - letters.MidPoint().y * mockup.Scale);
        var fronts = build.Artwork.Glyphs.Select(glyph => place.Of(glyph.Shape.Paths, toleranceMm)).ToList();
        var insets = look.Rim is { } rim
            ? build.Artwork.Glyphs.Select(glyph => place.Of(glyph.Shape.Offset(-rim.WidthMm).Paths, toleranceMm))
                .ToList()
            : [];
        var panel = look.Panel is null ? (RectD?)null : place.Of(PanelOf(build, letters));
        var panelFront = panel is null ? 0 : build.Spec.Construction.IsPanel ? LitPanelMm : FramedPanelMm;
        var back = panelFront + build.Spec.Construction.StandoffMm;
        return new SignSolid
        {
            Fronts = fronts,
            Insets = insets,
            Sides = look.DepthMm > 0
                ? fronts.SelectMany(front => SidesOf(front, back, back + look.DepthMm)).ToList() : [],
            PanelSides = panel is { } box ? SidesOf([box.AsPath()], 0, panelFront).ToList() : [],
            Panel = panel,
            PanelFront = panelFront,
            Back = back,
            Front = back + look.DepthMm,
            Bounds = Around(Clipper.GetBounds(new PathsD(fronts.SelectMany(front => front))), panel),
        };
    }

    /// <summary>The outer size of a sign on the wall, before it is placed.</summary>
    public static (double Width, double Height) SizeOf(SignBuild build)
    {
        var letters = Clipper.GetBounds(new PathsD(build.Artwork.Glyphs.SelectMany(glyph => glyph.Shape.Paths)));
        var all = HasPanel(build) ? Around(letters, PanelOf(build, letters)) : letters;
        return (all.Width, all.Height);
    }

    private static bool HasPanel(SignBuild build) =>
        build.Spec.Panel is not null || build.Spec.Construction.IsPanel;

    private static RectD PanelOf(SignBuild build, RectD letters)
    {
        var size = build.Spec.Panel ?? BackgroundPanel.SizeOf(build.Spec, build.Artwork);
        var (x, y) = (letters.MidPoint().x - size.WidthMm / 2, letters.MidPoint().y - size.HeightMm / 2);
        return new RectD(x, y, x + size.WidthMm, y + size.HeightMm);
    }

    private static RectD Around(RectD letters, RectD? panel) => panel is not { } box ? letters
        : new RectD(Math.Min(letters.left, box.left), Math.Min(letters.top, box.top),
            Math.Max(letters.right, box.right), Math.Max(letters.bottom, box.bottom));

    private static IEnumerable<SideWall> SidesOf(PathsD front, double low, double high)
    {
        foreach (var path in front)
        {
            var normals = path.Select((point, i) => NormalOf(point, path[(i + 1) % path.Count])).ToList();
            for (var i = 0; i < path.Count; i++)
            {
                var (before, own, after) = (normals[(i + path.Count - 1) % path.Count], normals[i],
                    normals[(i + 1) % path.Count]);
                yield return new SideWall(path[i], path[(i + 1) % path.Count], Between(before, own),
                    Between(after, own), low, high);
            }
        }
    }

    private static Vector2 NormalOf(PointD a, PointD b) =>
        Vector2.Normalize(new Vector2((float)(b.y - a.y), (float)(a.x - b.x)));

    private static Vector2 Between(Vector2 neighbor, Vector2 own) =>
        Vector2.Dot(neighbor, own) > RoundCosine ? Vector2.Normalize(neighbor + own) : own;

    private readonly record struct Placement(double Scale, double X, double Y)
    {
        public PathsD Of(PathsD paths, double toleranceMm)
        {
            var (scale, x, y) = (Scale, X, Y);
            var placed = new PathsD(paths.Select(path =>
                new PathD(path.Select(p => new PointD(p.x * scale + x, p.y * scale + y)))));
            return new PathsD(Clipper.RamerDouglasPeucker(placed, toleranceMm).Where(path => path.Count > 2));
        }

        public RectD Of(RectD box) =>
            new(box.left * Scale + X, box.top * Scale + Y, box.right * Scale + X, box.bottom * Scale + Y);
    }
}
