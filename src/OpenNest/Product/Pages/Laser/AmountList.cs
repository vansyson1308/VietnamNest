#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages.Laser;

/// <summary>A quote's lines as a narrow column: what on the left, how much on the right.</summary>
internal sealed class AmountList : Control
{
    private const int LineGap = 8;

    private IReadOnlyList<(string What, string Detail, string Amount)> lines = [];

    public AmountList()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        Font = Theme.Small;
        Margin = new Padding(0);
        TabStop = false;
        Size = new Size(200, 20);
        AccessibleRole = AccessibleRole.List;
    }

    public void Show(Quote quote)
    {
        var shown = quote.Lines
            .Select(line => (line.Description, Detail(line), MoneyText.Format(line.AmountVnd))).ToList();
        if (quote.DiscountVnd > 0)
        {
            shown.Add(($"Chiết khấu {PriceText.Number(quote.DiscountPercent)}%", "",
                $"-{MoneyText.Format(quote.DiscountVnd)}"));
        }
        if (quote.VatVnd > 0)
            shown.Add(($"VAT {quote.VatPercent}%", "", MoneyText.Format(quote.VatVnd)));
        lines = shown;
        AccessibleName = string.Join(". ", lines.Select(line => $"{line.What} {line.Amount}"));
        FitHeight();
        Invalidate();
    }

    public override Size GetPreferredSize(Size proposedSize) => new(Width, TotalHeight());

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        FitHeight();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Painting.Behind(this));
        var top = 0;
        foreach (var line in lines)
        {
            var amountWidth = Painting.Measure(line.Amount, Theme.SmallBold).Width;
            var height = HeightOf(line);
            TextRenderer.DrawText(e.Graphics, line.Amount, Theme.SmallBold,
                new Rectangle(Width - amountWidth, top, amountWidth, height), Theme.Text, TextFormatFlags.NoPrefix);
            var box = new Rectangle(0, top, Width - amountWidth - Theme.Gap, height);
            TextRenderer.DrawText(e.Graphics, line.What, Font, box, Theme.Text, Painting.Wrapped);
            if (line.Detail.Length > 0)
            {
                box.Y += Painting.Measure(line.What, Font, box.Width).Height;
                TextRenderer.DrawText(e.Graphics, line.Detail, Font, box, Theme.Muted, Painting.Wrapped);
            }
            top += height + LineGap;
        }
    }

    private static string Detail(QuoteLine line) => line.Quantity == 1
        ? ""
        : $"{PriceText.Number(line.Quantity)} {line.Unit} × {MoneyText.Format(line.UnitPriceVnd)}";

    private int HeightOf((string What, string Detail, string Amount) line)
    {
        var width = Width - Painting.Measure(line.Amount, Theme.SmallBold).Width - Theme.Gap;
        return Painting.Measure(line.What, Font, width).Height
            + (line.Detail.Length > 0 ? Painting.Measure(line.Detail, Font, width).Height : 0);
    }

    private int TotalHeight() => lines.Count == 0 ? 0 : lines.Sum(HeightOf) + (lines.Count - 1) * LineGap;

    private void FitHeight()
    {
        var height = TotalHeight();
        if (Height != height)
            Height = height;
    }
}
