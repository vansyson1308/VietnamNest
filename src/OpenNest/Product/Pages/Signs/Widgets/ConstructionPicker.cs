#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Pictures;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Signs.Widgets;

/// <summary>The kinds of raised letters as cards with a picture of their cross-section.</summary>
internal sealed class ConstructionPicker : Control
{
    private const int Columns = 2;
    private const int PictureHeight = 46;
    private const int CardPadding = 8;

    private readonly ToolTip tips = new() { InitialDelay = 300, AutoPopDelay = 15_000 };
    private IReadOnlyList<SignConstruction> kinds = [];
    private int selected = -1;
    private int hot = -1;

    public ConstructionPicker()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        Margin = new Padding(0);
        AccessibleRole = AccessibleRole.List;
    }

    /// <summary>Raised when the person picks another kind.</summary>
    public event Action<SignConstruction>? Picked;

    private static int CardHeight => CardPadding * 2 + PictureHeight + 6 + Theme.Small.Height * 2;

    public void Show(IReadOnlyList<SignConstruction> shown, string selectedId)
    {
        kinds = shown;
        selected = kinds.ToList().FindIndex(kind => kind.Id == selectedId);
        AccessibleName = selected < 0 ? "Kiểu chữ" : kinds[selected].Name;
        FitHeight();
        Invalidate();
    }

    public override Size GetPreferredSize(Size proposedSize) => new(Width, TotalHeight());

    /// <summary>Picks a card as a click on it does.</summary>
    public void Pick(int index)
    {
        if (index < 0 || index >= kinds.Count || index == selected)
            return;
        selected = index;
        Invalidate();
        Picked?.Invoke(kinds[index]);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        FitHeight();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Painting.Behind(this));
        for (var i = 0; i < kinds.Count; i++)
            DrawCard(graphics, i);
        if (Focused && ShowFocusCues && selected >= 0)
            Painting.FocusRing(graphics, BoxOf(selected));
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var step = e.KeyCode switch
        {
            Keys.Left => -1,
            Keys.Right => 1,
            Keys.Up => -Columns,
            Keys.Down => Columns,
            _ => 0,
        };
        Pick(selected + step);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        SetHot(IndexAt(e.Location));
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
        Pick(IndexAt(e.Location));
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

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            tips.Dispose();
        base.Dispose(disposing);
    }

    private void DrawCard(Graphics graphics, int index)
    {
        var box = BoxOf(index);
        var isOn = index == selected;
        Painting.Box(graphics, box, isOn ? Theme.AccentSoft : Theme.Surface,
            isOn ? Theme.Accent : index == hot ? Theme.Muted : Theme.Border);
        var picture = new RectangleF(box.X + CardPadding, box.Y + CardPadding, box.Width - CardPadding * 2,
            PictureHeight);
        SectionPicture.Draw(graphics, kinds[index], picture);
        var text = new Rectangle(box.X + 4, (int)picture.Bottom + 6, box.Width - 8, Theme.Small.Height * 2);
        TextRenderer.DrawText(graphics, kinds[index].Name, isOn ? Theme.SmallBold : Theme.Small, text, Theme.Text,
            Painting.Wrapped | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis);
    }

    private void SetHot(int index)
    {
        if (hot == index)
            return;
        hot = index;
        tips.SetToolTip(this, index < 0 ? "" : kinds[index].Description);
        Invalidate();
    }

    private Rectangle BoxOf(int index)
    {
        var width = (Width - Theme.Gap * (Columns - 1)) / Columns;
        return new Rectangle(index % Columns * (width + Theme.Gap), index / Columns * (CardHeight + Theme.Gap), width,
            CardHeight);
    }

    private int IndexAt(Point point)
    {
        for (var i = 0; i < kinds.Count; i++)
        {
            if (BoxOf(i).Contains(point))
                return i;
        }
        return -1;
    }

    private int TotalHeight()
    {
        var rows = (kinds.Count + Columns - 1) / Columns;
        return System.Math.Max(0, rows * (CardHeight + Theme.Gap) - Theme.Gap);
    }

    private void FitHeight()
    {
        if (Height != TotalHeight())
            Height = TotalHeight();
    }
}
