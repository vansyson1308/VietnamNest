#nullable enable
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Model;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages.Signs.Widgets;

/// <summary>What the customer pays, large, with discount and tax above it and the shop's profit below.</summary>
internal sealed class TotalBox : Control
{
    private IReadOnlyList<TotalLine> lines = [];
    private string total = "";
    private string profit = "";
    private bool isLoss;
    private bool isOld;

    public TotalBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        Margin = new Padding(0);
        AccessibleRole = AccessibleRole.StaticText;
    }

    private static int LineHeight => Theme.Small.Height + 3;
    private static int TotalHeight => Theme.Figure.Height;

    public void Show(Quote quote, bool hidesCost, bool old)
    {
        lines = PriceCards.TotalsOf(quote);
        total = quote.Lines.Count == 0 ? "0 đ" : VietnameseMoney.Format(quote.TotalVnd);
        profit = PriceCards.ProfitOf(quote, hidesCost);
        (isLoss, isOld) = (quote.ProfitVnd < 0, old);
        AccessibleName = $"Tổng {total}";
        Height = WantedHeight;
        Invalidate();
    }

    public override Size GetPreferredSize(Size proposedSize) => new(Width, WantedHeight);

    private int WantedHeight => lines.Count * LineHeight + TotalHeight + LineHeight;

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Painting.Behind(this));
        var row = new Rectangle(0, 0, Width, LineHeight);
        foreach (var line in lines)
        {
            TextRenderer.DrawText(graphics, line.Name, Theme.Small, row, Theme.Muted, Painting.OneLine);
            TextRenderer.DrawText(graphics, line.Amount, Theme.Small, row, Theme.Text,
                Painting.OneLine | TextFormatFlags.Right);
            row.Y += LineHeight;
        }
        var large = new Rectangle(0, row.Y, Width, TotalHeight);
        TextRenderer.DrawText(graphics, "Tổng", Theme.Section, large, Theme.Text, Painting.OneLine);
        TextRenderer.DrawText(graphics, total, Theme.Figure, large, isOld ? Theme.Disabled : Theme.Accent,
            Painting.OneLine | TextFormatFlags.Right);
        row.Y = large.Bottom;
        TextRenderer.DrawText(graphics, profit, Theme.Small, row, isLoss ? Theme.Problem : Theme.Good,
            Painting.OneLine | TextFormatFlags.Right);
    }
}
