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

/// <summary>The ways to price the sign, one under another, one of them picked.</summary>
internal sealed class PriceOptions : Control
{
    private const int RowPadding = 7;
    private const int RadioSize = 16;

    private IReadOnlyList<PriceCard> cards = [];
    private int hot = -1;
    private bool isOld;

    public PriceOptions()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        Margin = new Padding(0);
        AccessibleRole = AccessibleRole.List;
    }

    public event Action<PriceMethod>? Picked;

    public int Count => cards.Count;

    /// <param name="old">Fades the amounts while new ones are being worked out.</param>
    public void Show(IReadOnlyList<PriceCard> shown, bool old)
    {
        (cards, isOld) = (shown, old);
        AccessibleName = string.Join(". ", cards.Select(card => $"{card.Title} {card.Amount}"));
        FitHeight();
        Invalidate();
    }

    public void Pick(int index)
    {
        if (index >= 0 && index < cards.Count && !cards[index].IsChosen)
            Picked?.Invoke(cards[index].Method);
    }

    public override Size GetPreferredSize(Size proposedSize) => new(Width, TotalHeight());

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        FitHeight();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Painting.Behind(this));
        var top = 0;
        for (var i = 0; i < cards.Count; i++)
        {
            var box = new Rectangle(0, top, Width, RowHeight(cards[i]));
            DrawCard(graphics, cards[i], box, i == hot);
            top = box.Bottom + Theme.Gap;
        }
        if (Focused && ShowFocusCues)
            Painting.FocusRing(graphics, ClientRectangle);
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Up or Keys.Down)
            Pick(cards.ToList().FindIndex(card => card.IsChosen) + (e.KeyCode == Keys.Down ? 1 : -1));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        SetHot(IndexAt(e.Y));
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        SetHot(-1);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        Pick(IndexAt(e.Y));
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    private void DrawCard(Graphics graphics, PriceCard card, Rectangle box, bool isHot)
    {
        Painting.Box(graphics, box, card.IsChosen ? Theme.AccentSoft : Theme.Surface,
            card.IsChosen ? Theme.Accent : isHot ? Theme.Muted : Theme.Border);
        DrawRadio(graphics, new Rectangle(box.X + 10, box.Y + RowPadding + 3, RadioSize, RadioSize), card.IsChosen);
        var left = box.X + 10 + RadioSize + 6;
        var line = new Rectangle(left, box.Y + RowPadding, box.Right - left - 8, LineHeight);
        var amountWidth = Painting.Measure(card.Amount, Theme.BodyBold).Width;
        var room = line.Width - amountWidth - 2;
        var title = Painting.Measure(card.Title, Theme.Small).Width <= room ? card.Title : card.ShortTitle;
        TextRenderer.DrawText(graphics, title, Theme.Small, line with { Width = room }, Theme.Text, Painting.OneLine);
        TextRenderer.DrawText(graphics, card.Amount, Theme.BodyBold, line, isOld ? Theme.Disabled : Theme.Text,
            Painting.OneLine | TextFormatFlags.Right);
        var next = line.Bottom;
        if (card.Verdict.Length > 0)
        {
            var verdict = new Rectangle(left, next, line.Width, SmallHeight);
            TextRenderer.DrawText(graphics, card.Verdict, Theme.Small, verdict,
                isOld ? Theme.Disabled : ColorOf(card.Tone), Painting.OneLine);
            next = verdict.Bottom;
        }
        if (!ShowsExplanation(card))
            return;
        var text = new Rectangle(left, next + 2, line.Width, box.Bottom - next - RowPadding);
        TextRenderer.DrawText(graphics, card.Explanation, Theme.Small, text, Theme.Muted, Painting.Wrapped);
    }

    private static void DrawRadio(Graphics graphics, Rectangle box, bool isOn)
    {
        Painting.Box(graphics, box, Theme.Surface, isOn ? Theme.Accent : Theme.FieldBorder, RadioSize / 2f);
        if (isOn)
            Painting.Box(graphics, Rectangle.Inflate(box, -4, -4), Theme.Accent, Theme.Accent, RadioSize / 2f);
    }

    private static Color ColorOf(PriceTone tone) => tone switch
    {
        PriceTone.Good => Theme.Good,
        PriceTone.Low => Theme.Warning,
        PriceTone.Loss => Theme.Problem,
        _ => Theme.Muted,
    };

    private static int LineHeight => Theme.BodyBold.Height + 2;
    private static int SmallHeight => Theme.Small.Height + 1;

    private static bool ShowsExplanation(PriceCard card) => card.IsChosen && card.Explanation.Length > 0;

    private int RowHeight(PriceCard card)
    {
        var height = RowPadding * 2 + LineHeight + (card.Verdict.Length > 0 ? SmallHeight : 0);
        if (!ShowsExplanation(card))
            return height;
        var width = Width - 10 - RadioSize - 6 - 8;
        return height + 2 + Painting.Measure(card.Explanation, Theme.Small, width).Height;
    }

    private int TotalHeight() => cards.Count == 0
        ? 0
        : cards.Sum(RowHeight) + (cards.Count - 1) * Theme.Gap;

    private void FitHeight()
    {
        if (Height != TotalHeight())
            Height = TotalHeight();
    }

    private void SetHot(int index)
    {
        if (hot == index)
            return;
        hot = index;
        Ui.Tip(this, index < 0 || cards[index].IsChosen ? "" : cards[index].Explanation);
        Invalidate();
    }

    private int IndexAt(int y)
    {
        var top = 0;
        for (var i = 0; i < cards.Count; i++)
        {
            var bottom = top + RowHeight(cards[i]);
            if (y >= top && y < bottom)
                return i;
            top = bottom + Theme.Gap;
        }
        return -1;
    }
}
