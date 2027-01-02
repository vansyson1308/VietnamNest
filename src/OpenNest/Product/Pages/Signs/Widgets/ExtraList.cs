#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Model;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages.Signs.Widgets;

/// <summary>What is sold beside the signs. A click changes a line, the cross takes it out.</summary>
internal sealed class ExtraList : Control
{
    private const int RowHeight = 34;
    private const int CloseSize = 14;

    private IReadOnlyList<ExtraItem> items = [];
    private int hot = -1;
    private bool isOnClose;

    public ExtraList()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = false;
        Margin = new Padding(0);
        Height = 0;
        AccessibleRole = AccessibleRole.List;
    }

    public event Action<int>? EditClicked;
    public event Action<int>? RemoveClicked;

    public void Show(IReadOnlyList<ExtraItem> shown)
    {
        items = shown;
        hot = -1;
        AccessibleName = string.Join(". ",
            items.Select(item => $"{item.Name} {VietnameseMoney.Format(item.PriceVnd)}"));
        Height = TotalHeight;
        Invalidate();
    }

    private int TotalHeight => items.Count * RowHeight;

    public override Size GetPreferredSize(Size proposedSize) => new(Width, TotalHeight);

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Painting.Behind(this));
        for (var i = 0; i < items.Count; i++)
        {
            var box = new Rectangle(0, i * RowHeight, Width, RowHeight);
            if (i == hot)
                Painting.Box(graphics, box, Theme.Sunken, Color.Transparent);
            var amount = VietnameseMoney.Format(items[i].PriceVnd);
            var line = new Rectangle(2, box.Y, Width - CloseSize - 14, RowHeight);
            var room = line.Width - Painting.Measure(amount, Theme.BodyBold).Width - 4;
            TextRenderer.DrawText(graphics, items[i].Name, Theme.Body, line with { Width = room }, Theme.Text,
                Painting.OneLine);
            TextRenderer.DrawText(graphics, amount, Theme.BodyBold, line, Theme.Text,
                Painting.OneLine | TextFormatFlags.Right);
            Icons.Draw(graphics, IconKind.Close,
                new RectangleF(Width - CloseSize - 4, box.Y + (RowHeight - CloseSize) / 2f, CloseSize, CloseSize),
                i == hot && isOnClose ? Theme.Problem : Theme.Muted);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        hot = e.Y / RowHeight < items.Count ? e.Y / RowHeight : -1;
        isOnClose = e.X > Width - CloseSize - 10;
        Cursor = hot >= 0 ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hot = -1;
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (hot < 0)
            return;
        if (isOnClose)
            RemoveClicked?.Invoke(hot);
        else
            EditClicked?.Invoke(hot);
    }
}
