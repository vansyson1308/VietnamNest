#nullable enable
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using Clipper2Lib;
using OpenNest.Product.Pages.Signs.Model;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;
using ShopRegion = VietnamNest.Shop.Shapes.Region;

namespace OpenNest.Product.Pages.Signs.Drawing;

/// <summary>The sign on the wall as the customer will see it, by day or lit at night.</summary>
internal sealed class FrontScene : Scene
{
    private static readonly Color DayWall = Color.FromArgb(232, 236, 240);
    private static readonly Color NightWall = Color.FromArgb(28, 34, 46);

    // Sides are drawn no deeper than this on screen, so thick letters stay readable.
    private const float MostDepth = 14;

    private readonly SignBuild build;
    private readonly bool isNight;
    private readonly Color faceColor;
    private readonly Color sideColor;
    private readonly Color panelColor;
    private readonly RectD? panel;
    private readonly IReadOnlyList<PathsD> faces;
    private readonly IReadOnlyDictionary<int, NoticeLevel> marked;
    private readonly RectD letters;

    public FrontScene(SignBuild build, PriceBook prices, bool isNight)
    {
        (this.build, this.isNight) = (build, isNight);
        var construction = build.Spec.Construction;
        var front = MaterialChoices.FrontOf(construction);
        var face = construction.Layers.FirstOrDefault(layer => layer.Role is LayerRole.Face or LayerRole.Diffuser);
        faceColor = SignColors.Of(prices.Material(face?.MaterialId ?? ""), build.Spec.FaceColor);
        sideColor = SideColor(construction);
        panelColor = SignColors.Of(prices.Material(construction.IsPanel
            ? front?.MaterialId ?? "" : build.Spec.Panel?.MaterialId ?? ""));
        letters = new RectD(0, 0, build.Artwork.WidthMm, build.Artwork.HeightMm);
        panel = PanelBox(construction);
        var rim = construction.Layers.FirstOrDefault(layer => layer.Role == LayerRole.Rim)?.RimWidthMm ?? 0;
        faces = build.Artwork.Glyphs.Select(glyph => rim > 0 ? glyph.Shape.Offset(-rim).Paths : glyph.Shape.Paths)
            .ToList();
        marked = Marked(build.Notices);
    }

    public override RectD Bounds => panel ?? letters;
    public override Color Background => isNight ? NightWall : DayWall;
    private bool HasRim => build.Spec.Construction.Layers.Any(layer => layer.Role == LayerRole.Rim);
    private bool IsPanel => build.Spec.Construction.IsPanel;
    private Lighting Light => build.Spec.Construction.Lighting;

    public override string Caption => isNight && Light == Lighting.None ? "Kiểu này không có đèn" : "";

    public override int GlyphAt(PointD point)
    {
        for (var i = 0; i < build.Artwork.Glyphs.Count; i++)
        {
            var shape = build.Artwork.Glyphs[i].Shape;
            if (point.x >= shape.MinX && point.x <= shape.MaxX && point.y >= shape.MinY && point.y <= shape.MaxY)
                return i;
        }
        return NoGlyph;
    }

    public override void Paint(Graphics graphics, SceneView view, int selected)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        PaintPanel(graphics, view);
        var depth = System.Math.Clamp((float)build.ReturnDepthMm * view.Scale * 0.5f, 0, MostDepth);
        if (isNight)
            PaintGlow(graphics, view);
        if (!IsPanel)
            PaintSides(graphics, view, depth);
        PaintFaces(graphics, view);
        PaintMarks(graphics, view, selected);
        PaintDimensions(graphics, view);
    }

    private void PaintPanel(Graphics graphics, SceneView view)
    {
        if (panel is not { } box)
            return;
        var screen = view.ToScreen(box);
        using var fill = new SolidBrush(AtNight(panelColor));
        using var edge = new Pen(Blend(panelColor, Color.Black, 0.35));
        graphics.FillRectangle(fill, screen);
        graphics.DrawRectangle(edge, screen.X, screen.Y, screen.Width, screen.Height);
    }

    private void PaintSides(Graphics graphics, SceneView view, float depth)
    {
        if (depth < 1)
            return;
        using var side = new SolidBrush(AtNight(sideColor));
        foreach (var glyph in build.Artwork.Glyphs)
        {
            for (var step = depth; step > 0; step -= 1)
            {
                using var path = view.ToPath(glyph.Shape.Paths, step * 0.8f, step * 0.8f);
                graphics.FillPath(side, path);
            }
        }
    }

    private void PaintFaces(Graphics graphics, SceneView view)
    {
        var isLit = isNight && Light == Lighting.Front;
        using var rim = new SolidBrush(AtNight(sideColor));
        using var fill = new SolidBrush(isLit ? Blend(faceColor, SignColors.WarmLight, 0.35) : AtNight(faceColor));
        using var edge = new Pen(Color.FromArgb(isNight ? 40 : 90, 30, 36, 46));
        for (var i = 0; i < faces.Count; i++)
        {
            using var outline = view.ToPath(build.Artwork.Glyphs[i].Shape.Paths);
            if (HasRim)
                graphics.FillPath(rim, outline);
            using var face = view.ToPath(faces[i]);
            graphics.FillPath(fill, face);
            graphics.DrawPath(edge, outline);
        }
    }

    /// <summary>Light on the wall: a few wide, faint lines over each other.</summary>
    private void PaintGlow(Graphics graphics, SceneView view)
    {
        if (Light == Lighting.None)
            return;
        var reach = System.Math.Clamp((float)letters.Height * view.Scale * 0.12f, 6, 46);
        using var outline = view.ToPath(build.Artwork.Outline.Paths);
        for (var i = 1; i <= 6; i++)
        {
            using var pen = new Pen(Color.FromArgb(Light == Lighting.Halo ? 34 : 18, SignColors.WarmLight),
                reach * 2 * i / 6)
            { LineJoin = LineJoin.Round };
            graphics.DrawPath(pen, outline);
        }
    }

    private void PaintMarks(Graphics graphics, SceneView view, int selected)
    {
        foreach (var (glyph, level) in marked.Where(mark => mark.Key < faces.Count && mark.Value > NoticeLevel.Info))
            Outline(glyph, level == NoticeLevel.Problem ? Theme.Problem : Theme.Warning, 1.6f);
        if (selected >= 0 && selected < faces.Count)
            Outline(selected, Theme.Accent, 3);

        void Outline(int glyph, Color color, float width)
        {
            using var path = view.ToPath(build.Artwork.Glyphs[glyph].Shape.Paths);
            using var pen = new Pen(color, width) { LineJoin = LineJoin.Round };
            graphics.DrawPath(pen, path);
        }
    }

    private void PaintDimensions(Graphics graphics, SceneView view)
    {
        if (letters.Width <= 0)
            return;
        var color = isNight ? Color.FromArgb(168, 178, 194) : Theme.Muted;
        var all = view.ToScreen(Bounds);
        Dimensions.Horizontal(graphics, all.Left, all.Right, all.Bottom + 30, Bounds.Width, color, Background);
        Dimensions.Vertical(graphics, all.Left - 26, all.Top, all.Bottom, Bounds.Height, color, Background);
        foreach (var line in build.Artwork.Glyphs.Where(glyph => char.IsLetterOrDigit(glyph.Text[0]))
            .GroupBy(glyph => glyph.Line).Where(_ => build.Spec.Artwork is null))
        {
            var bottom = (line.Min(glyph => Baseline(glyph)), line.First().HeightMm);
            var (from, to) = (view.ToScreen(0, bottom.Item1), view.ToScreen(0, bottom.Item1 + bottom.HeightMm));
            Dimensions.Vertical(graphics, all.Right + 28, to.Y, from.Y, bottom.HeightMm, color, Background);
        }
    }

    // A plain capital stands on the baseline; marks below and tails hang under it.
    private static double Baseline(SignGlyph glyph) => glyph.Shape.MinY;

    private RectD? PanelBox(SignConstruction construction)
    {
        if (build.Spec.Panel is { } asked)
        {
            var (x, y) = ((letters.Width - asked.WidthMm) / 2, (letters.Height - asked.HeightMm) / 2);
            return new RectD(x, y, x + asked.WidthMm, y + asked.HeightMm);
        }
        var around = System.Math.Max(60, letters.Height * 0.2);
        return construction.IsPanel
            ? new RectD(-around, -around, letters.Width + around, letters.Height + around)
            : null;
    }

    private Color SideColor(SignConstruction construction) => construction switch
    {
        { ReturnMaterialId: { } id } when id.Contains("inox") => Color.FromArgb(150, 156, 163),
        { ReturnMaterialId: { } id } when id.Contains("nhom") => Color.FromArgb(168, 174, 180),
        { ReturnMaterialId: { } id } when id.Contains("formex") => Color.FromArgb(206, 208, 206),
        { ReturnMaterialId: not null } => Blend(faceColor, Color.Black, 0.3),
        _ => Color.FromArgb(214, 214, 208),
    };

    private Color AtNight(Color color) => isNight ? Blend(color, NightWall, 0.72) : color;

    private static Color Blend(Color color, Color with, double share) => Color.FromArgb(
        (int)(color.R + (with.R - color.R) * share), (int)(color.G + (with.G - color.G) * share),
        (int)(color.B + (with.B - color.B) * share));

    private static Dictionary<int, NoticeLevel> Marked(IReadOnlyList<Notice> notices)
    {
        var levels = new Dictionary<int, NoticeLevel>();
        foreach (var notice in notices)
        {
            foreach (var glyph in notice.Glyphs)
                levels[glyph] = (NoticeLevel)System.Math.Max((int)levels.GetValueOrDefault(glyph), (int)notice.Level);
        }
        return levels;
    }
}
