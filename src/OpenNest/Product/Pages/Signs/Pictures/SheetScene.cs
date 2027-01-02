#nullable enable
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using Clipper2Lib;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Model;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using ShopRegion = VietnamNest.Shop.Shapes.Region;

namespace OpenNest.Product.Pages.Signs.Pictures;

/// <summary>One sheet with its pieces and the leftovers worth keeping.</summary>
internal sealed class SheetScene : Scene
{
    private const int SmallestText = 26;

    private readonly CutSheet sheet;
    private readonly IReadOnlyList<OffcutProposal> leftovers;
    private readonly IReadOnlyList<ShopRegion> pieces;
    private readonly Color color;

    /// <param name="chosenColor">The color picked for a sheet that comes in many.</param>
    public SheetScene(CutSheet sheet, IReadOnlyList<OffcutProposal> offcuts, PriceBook prices, string chosenColor)
    {
        this.sheet = sheet;
        leftovers = offcuts.Where(offcut => offcut.MaterialId == sheet.Stock.MaterialId
            && offcut.SheetNumber == sheet.Number).ToList();
        pieces = sheet.Parts.Select(part => part.OnSheet()).ToList();
        color = Blend(SignColors.Of(prices.Material(sheet.Stock.MaterialId), chosenColor), Theme.Accent, 0.12);
    }

    public override RectD Bounds => new(0, 0, sheet.Stock.LengthMm, sheet.Stock.WidthMm);
    public override Color Background => Theme.Sunken;
    public override int MarginPixels => 44;

    public override string Caption => $"{sheet.Stock.Name}: {sheet.Parts.Count} chi tiết, dùng "
        + $"{PriceText.Number(sheet.Usage * 100, 0)}% tấm, cắt {PriceText.Number(sheet.CutLengthMm / 1000, 1)} m";

    public override IReadOnlyList<ViewShape> Targets =>
        sheet.Parts.Select((part, i) => Target(pieces[i], part)).ToList();

    public override void Paint(Graphics graphics, ViewMap map, object? selected)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        PaintSheet(graphics, map);
        foreach (var leftover in leftovers)
            PaintLeftover(graphics, map, leftover);
        PaintPieces(graphics, map, selected as PlacedPart);
        var box = ToScreen(map, Bounds);
        Dimensions.Horizontal(graphics, box.Left, box.Right, box.Bottom + 22, Bounds.Width, Theme.Muted, Background);
        Dimensions.Vertical(graphics, box.Left - 22, box.Top, box.Bottom, Bounds.Height, Theme.Muted, Background);
    }

    private void PaintSheet(Graphics graphics, ViewMap map)
    {
        var outline = sheet.Stock.Outline
            ?? ShopRegion.Rectangle(0, 0, sheet.Stock.LengthMm, sheet.Stock.WidthMm);
        using var path = ShapePainter.ToPath(outline.Paths, map);
        using var fill = new SolidBrush(Theme.Surface);
        using var edge = new Pen(Theme.Muted, 1.4f);
        graphics.FillPath(fill, path);
        graphics.DrawPath(edge, path);
    }

    private void PaintPieces(Graphics graphics, ViewMap map, PlacedPart? picked)
    {
        using var fill = new SolidBrush(color);
        using var edge = new Pen(Theme.Accent, 1.1f);
        using var strong = new Pen(Theme.Warning, 2.5f);
        for (var i = 0; i < pieces.Count; i++)
        {
            using var path = ShapePainter.ToPath(pieces[i].Paths, map);
            graphics.FillPath(fill, path);
            graphics.DrawPath(ReferenceEquals(sheet.Parts[i], picked) ? strong : edge, path);
        }
    }

    private static void PaintLeftover(Graphics graphics, ViewMap map, OffcutProposal leftover)
    {
        using var path = ShapePainter.ToPath(leftover.OnSheet.Paths, map);
        using var fill = new HatchBrush(HatchStyle.LightUpwardDiagonal, Color.FromArgb(120, Theme.Good),
            Theme.GoodSoft);
        using var edge = new Pen(Theme.Good, 1.4f) { DashStyle = DashStyle.Dash };
        graphics.FillPath(fill, path);
        graphics.DrawPath(edge, path);
        if (!leftover.IsRectangle)
            return;
        var bounds = leftover.OnSheet.Bounds;
        var box = Rectangle.Round(ToScreen(map, bounds));
        var measures = $"{PriceText.Number(bounds.Width, 0)} x {PriceText.Number(bounds.Height, 0)}";
        var text = $"Cất kho {measures}";
        var size = TextRenderer.MeasureText(text, Theme.Small);
        if (box.Width < size.Width + 8)
        {
            text = $"Cất kho\n{measures}";
            size = TextRenderer.MeasureText(text, Theme.Small);
        }
        if (box.Height < System.Math.Max(SmallestText, size.Height) || box.Width < size.Width + 8)
            return;
        var at = new Rectangle(box.X + (box.Width - size.Width) / 2, box.Y + (box.Height - size.Height) / 2,
            size.Width, size.Height);
        using var back = new SolidBrush(Theme.GoodSoft);
        graphics.FillRectangle(back, at);
        TextRenderer.DrawText(graphics, text, Theme.Small, at, Theme.Good,
            TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter);
    }
}
