#nullable enable
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using Clipper2Lib;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Model;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Signs.Pictures;

/// <summary>The sign on the wall as the customer will see it, by day or lit at night.</summary>
internal sealed class FrontScene : Scene
{
    private static readonly Color DayWall = Color.FromArgb(232, 236, 240);
    private static readonly Color NightWall = Color.FromArgb(28, 34, 46);

    // Sides are drawn no deeper than this on screen, so thick letters stay readable.
    private const float MostDepth = 14;
    private const float CrowdedStep = 22;
    private const int GlowSteps = 16;

    private readonly SignBuild build;
    private readonly bool isNight;
    private readonly Color faceColor;
    private readonly Color sideColor;
    private readonly Color panelColor;
    private readonly RectD? panel;
    private readonly IReadOnlyList<PathsD> faces;
    private readonly IReadOnlyDictionary<int, NoticeLevel> marked;
    private readonly RectD letters;

    /// <param name="showsTrouble">Outlines letters with warnings, which customers need not see.</param>
    public FrontScene(SignBuild build, PriceBook prices, bool isNight, bool showsTrouble)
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
        marked = Marked(showsTrouble ? build.Notices : []);
    }

    public override RectD Bounds => panel ?? letters;
    public override Color Background => isNight ? NightWall : DayWall;
    private bool HasRim => build.Spec.Construction.Layers.Any(layer => layer.Role == LayerRole.Rim);
    private bool IsPanel => build.Spec.Construction.IsPanel;
    private Lighting Light => build.Spec.Construction.Lighting;

    public override string Caption => isNight && Light == Lighting.None ? "Kiểu này không có đèn" : "";

    public override int MarginPixels => 48;
    public override IReadOnlyList<ViewShape> Targets => TargetsOf(build.Artwork);

    public override void Paint(Graphics graphics, ViewMap map, object? selected)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        PaintPanel(graphics, map);
        var depth = System.Math.Clamp((float)(build.ReturnDepthMm * map.Scale * 0.5), 0, MostDepth);
        if (isNight)
            PaintGlow(graphics, map);
        if (!IsPanel)
            PaintSides(graphics, map, depth);
        PaintFaces(graphics, map);
        PaintMarks(graphics, map, selected);
        PaintDimensions(graphics, map);
    }

    private void PaintPanel(Graphics graphics, ViewMap map)
    {
        if (panel is not { } box)
            return;
        var screen = ToScreen(map, box);
        using var fill = new SolidBrush(AtNight(panelColor));
        using var edge = new Pen(Blend(panelColor, Color.Black, 0.35));
        graphics.FillRectangle(fill, screen);
        graphics.DrawRectangle(edge, screen.X, screen.Y, screen.Width, screen.Height);
    }

    private void PaintSides(Graphics graphics, ViewMap map, float depth)
    {
        if (depth < 1)
            return;
        using var side = new SolidBrush(AtNight(sideColor));
        foreach (var glyph in build.Artwork.Glyphs)
        {
            using var path = ShapePainter.ToPath(glyph.Shape.Paths, map);
            for (var step = depth; step > 0; step -= 1)
            {
                var state = graphics.Save();
                graphics.TranslateTransform(step * 0.8f, step * 0.8f);
                graphics.FillPath(side, path);
                graphics.Restore(state);
            }
        }
    }

    private void PaintFaces(Graphics graphics, ViewMap map)
    {
        var isLit = isNight && Light == Lighting.Front;
        using var rim = new SolidBrush(AtNight(sideColor));
        using var fill = new SolidBrush(isLit ? Blend(faceColor, SignColors.WarmLight, 0.35) : AtNight(faceColor));
        using var edge = new Pen(Color.FromArgb(isNight ? 40 : 90, 30, 36, 46));
        for (var i = 0; i < faces.Count; i++)
        {
            using var outline = ShapePainter.ToPath(build.Artwork.Glyphs[i].Shape.Paths, map);
            if (HasRim)
                graphics.FillPath(rim, outline);
            using var face = ShapePainter.ToPath(faces[i], map);
            graphics.FillPath(fill, face);
            graphics.DrawPath(edge, outline);
        }
    }

    /// <summary>Light on the wall: a few wide, faint lines over each other.</summary>
    private void PaintGlow(Graphics graphics, ViewMap map)
    {
        if (Light == Lighting.None)
            return;
        var reach = System.Math.Clamp((float)(letters.Height * map.Scale * 0.12), 6, 46);
        using var outline = ShapePainter.ToPath(build.Artwork.Outline.Paths, map);
        for (var i = 1; i <= GlowSteps; i++)
        {
            using var pen = new Pen(Color.FromArgb(Light == Lighting.Halo ? 15 : 8, SignColors.Glow),
                reach * 2 * i / GlowSteps)
            { LineJoin = LineJoin.Round };
            graphics.DrawPath(pen, outline);
        }
    }

    private void PaintMarks(Graphics graphics, ViewMap map, object? selected)
    {
        foreach (var (glyph, level) in marked.Where(mark => mark.Key < faces.Count && mark.Value > NoticeLevel.Info))
            Outline(glyph, level == NoticeLevel.Problem ? Theme.Problem : Theme.Warning, 1.6f);
        if (selected is int picked && picked < faces.Count)
            Outline(picked, Theme.Accent, 3);

        void Outline(int glyph, Color color, float width)
        {
            using var path = ShapePainter.ToPath(build.Artwork.Glyphs[glyph].Shape.Paths, map);
            // The light line under it keeps the mark visible on a face of nearly the same color.
            using var halo = new Pen(Color.FromArgb(isNight ? 120 : 220, Color.White), width + 2)
            {
                LineJoin = LineJoin.Round,
            };
            using var pen = new Pen(color, width) { LineJoin = LineJoin.Round };
            graphics.DrawPath(halo, path);
            graphics.DrawPath(pen, path);
        }
    }

    private void PaintDimensions(Graphics graphics, ViewMap map)
    {
        if (letters.Width <= 0)
            return;
        var color = isNight ? Color.FromArgb(168, 178, 194) : Theme.Muted;
        var all = ToScreen(map, Bounds);
        Dimensions.Horizontal(graphics, all.Left, all.Right, all.Bottom + 30, Bounds.Width, color, Background);
        Dimensions.Vertical(graphics, all.Left - 26, all.Top, all.Bottom, Bounds.Height, color, Background);
        if (build.Spec.Artwork is null)
            PaintLetterHeights(graphics, map, all.Right + 28, color);
    }

    private void PaintLetterHeights(Graphics graphics, ViewMap map, float x, Color color)
    {
        var heights = build.Artwork.Glyphs.GroupBy(glyph => glyph.Line).Select(line =>
        {
            var height = line.First().HeightMm;
            var baseline = BaselineOf(line, height);
            return (Mm: height, Top: map.ToScreen(0, baseline + height).Y, Bottom: map.ToScreen(0, baseline).Y);
        }).ToList();
        // Numbers of low lines would run into each other, so every other one stands further out.
        var isCrowded = heights.Count > 1
            && heights.Exists(line => !Dimensions.HasRoom(line.Top, line.Bottom, line.Mm));
        for (var i = 0; i < heights.Count; i++)
        {
            var (height, top, bottom) = heights[i];
            Dimensions.Vertical(graphics, isCrowded && i % 2 == 1 ? x + CrowdedStep : x, top, bottom, height, color,
                Background);
        }
    }

    /// <summary>Where capitals stand: dots and tails hang below it, so the most common lowest point counts.</summary>
    private static double BaselineOf(IEnumerable<SignGlyph> line, double height) => line
        .GroupBy(glyph => System.Math.Round(glyph.Shape.MinY / (height * 0.05)))
        .OrderByDescending(group => group.Count()).ThenByDescending(group => group.Key)
        .First().Max(glyph => glyph.Shape.MinY);

    private RectD? PanelBox(SignConstruction construction)
    {
        var size = build.Spec.Panel ?? (construction.IsPanel ? SignBuilder.UsualPanel(build.Artwork, "") : null);
        if (size is null || letters.Width <= 0)
            return null;
        var (x, y) = ((letters.Width - size.WidthMm) / 2, (letters.Height - size.HeightMm) / 2);
        return new RectD(x, y, x + size.WidthMm, y + size.HeightMm);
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
