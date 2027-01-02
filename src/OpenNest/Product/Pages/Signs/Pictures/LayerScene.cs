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

/// <summary>One layer of the letters in its place on the sign, with the LEDs when it is the back.</summary>
internal sealed class LayerScene : Scene
{
    // Runs of wire next to each other take different colors.
    private static readonly Color[] RunColors =
    [
        Color.FromArgb(214, 90, 16), Color.FromArgb(15, 110, 160), Color.FromArgb(150, 50, 120),
        Color.FromArgb(40, 130, 70),
    ];

    private static readonly LayerRole[] FrontOrder =
        [LayerRole.Panel, LayerRole.Diffuser, LayerRole.Rim, LayerRole.Face];

    private readonly SignBuild build;
    private readonly IReadOnlyList<(SignLayer Layer, Color Color, IReadOnlyList<PathsD> Shapes)> layers;
    private readonly LedModule? module;
    private readonly string caption;

    private LayerScene(SignBuild build, PriceBook prices, IReadOnlyList<SignLayer> shown, bool showsLeds)
    {
        this.build = build;
        layers = shown.Select(layer => (layer, SignColors.Of(prices.Material(layer.MaterialId),
            layer.Role is LayerRole.Face or LayerRole.Diffuser ? build.Spec.FaceColor : ""), ShapesOf(layer))).ToList();
        module = showsLeds && build.Leds is { } leds
            ? prices.LedModules.FirstOrDefault(module => module.Id == leds.ModuleId)
            : null;
        caption = showsLeds ? LedText(build.Leds, prices) : LayerText(shown, prices);
    }

    public override RectD Bounds => new(0, 0, build.Artwork.WidthMm, build.Artwork.HeightMm);
    public override string Caption => caption;
    public override int MarginPixels => 16;
    public override IReadOnlyList<ViewShape> Targets => TargetsOf(build.Artwork);

    public static LayerScene Front(SignBuild build, PriceBook prices) => new(build, prices,
        build.Spec.Construction.Layers.Where(layer => FrontOrder.Contains(layer.Role))
            .OrderBy(layer => System.Array.IndexOf(FrontOrder, layer.Role)).ToList(), false);

    public static LayerScene Back(SignBuild build, PriceBook prices) => new(build, prices,
        build.Spec.Construction.Layers.Where(layer => layer.Role is LayerRole.Back or LayerRole.Core).ToList(), true);

    public override void Paint(Graphics graphics, ViewMap map, object? selected)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        PaintLetterOutlines(graphics, map);
        using var edge = new Pen(Theme.Accent, 1.2f);
        foreach (var (_, color, shapes) in layers)
        {
            using var fill = new SolidBrush(color);
            foreach (var shape in shapes)
            {
                using var path = ShapePainter.ToPath(shape, map);
                graphics.FillPath(fill, path);
                graphics.DrawPath(edge, path);
            }
        }
        if (module is not null)
            PaintLeds(graphics, map, module);
        if (selected is int glyph && glyph < build.Artwork.Glyphs.Count)
        {
            using var path = ShapePainter.ToPath(build.Artwork.Glyphs[glyph].Shape.Paths, map);
            using var pen = new Pen(Theme.Warning, 2.5f);
            graphics.DrawPath(pen, path);
        }
    }

    private void PaintLetterOutlines(Graphics graphics, ViewMap map)
    {
        using var pen = new Pen(Theme.FieldBorder) { DashStyle = DashStyle.Dash };
        foreach (var glyph in build.Artwork.Glyphs)
        {
            using var path = ShapePainter.ToPath(glyph.Shape.Paths, map);
            graphics.DrawPath(pen, path);
        }
    }

    private void PaintLeds(Graphics graphics, ViewMap map, LedModule size)
    {
        var length = (float)(size.LengthMm * map.Scale);
        var width = System.Math.Max(2, (float)(size.WidthMm * map.Scale));
        PaintWires(graphics, map);
        foreach (var led in build.Leds!.Positions)
        {
            var state = graphics.Save();
            var at = map.ToScreen(led.X, led.Y);
            graphics.TranslateTransform(at.X, at.Y);
            graphics.RotateTransform((float)(-led.Radians * 180 / System.Math.PI));
            using var fill = new SolidBrush(ColorOf(led.Run));
            graphics.FillRectangle(fill, -length / 2, -width / 2, length, width);
            graphics.Restore(state);
        }
    }

    private void PaintWires(Graphics graphics, ViewMap map)
    {
        foreach (var run in build.Leds!.Positions.GroupBy(led => led.Run).Where(run => run.Count() > 1))
        {
            using var wire = new Pen(Color.FromArgb(150, ColorOf(run.Key)), 1);
            graphics.DrawLines(wire, run.Select(led => map.ToScreen(led.X, led.Y)).ToArray());
        }
    }

    private static Color ColorOf(int run) => RunColors[System.Math.Max(0, run - 1) % RunColors.Length];

    private IReadOnlyList<PathsD> ShapesOf(SignLayer layer)
    {
        if (layer.Role == LayerRole.Panel)
            return [];
        return build.Artwork.Glyphs.Select(glyph =>
        {
            var outline = glyph.Shape.Offset(layer.OffsetMm);
            return layer is { Role: LayerRole.Rim, RimWidthMm: > 0 }
                ? outline.Subtract(outline.Offset(-layer.RimWidthMm)).Paths
                : outline.Paths;
        }).ToList();
    }

    private static string LayerText(IReadOnlyList<SignLayer> shown, PriceBook prices) =>
        string.Join("; ", shown.Select(layer => $"{MaterialChoices.NameOf(layer.Role)}: "
            + (prices.Material(layer.MaterialId)?.Name ?? layer.MaterialId) + InsetText(layer)));

    private static string InsetText(SignLayer layer) => layer.OffsetMm switch
    {
        < 0 => $", cắt nhỏ hơn chữ {PriceText.Number(-layer.OffsetMm, 1)} mm mỗi bên",
        > 0 => $", rộng hơn chữ {PriceText.Number(layer.OffsetMm, 1)} mm mỗi bên",
        _ => "",
    };

    private static string LedText(LedLayout? leds, PriceBook prices)
    {
        if (leds is null || leds.Positions.Count == 0)
            return "Kiểu chữ này không gắn LED";
        var supplies = leds.PowerSupplies.Select(supply => $"{supply.Count} x "
            + (prices.PowerSupplies.FirstOrDefault(item => item.Id == supply.PowerSupplyId)?.Name
                ?? supply.PowerSupplyId));
        return $"{leds.Positions.Count} module LED, {leds.RunCount} nhánh dây, {PriceText.Number(leds.Watts, 0)} W. "
            + string.Join(", ", supplies);
    }
}
