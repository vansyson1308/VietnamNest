#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;

namespace OpenNest.Product.Pages.Signs.Widgets;

/// <summary>One tab for each sign of the order. Tabs narrow before they run out of room.</summary>
internal sealed class SignTabs : Control
{
    private const int Widest = 220;
    private const int Narrowest = 70;
    private const int CloseSize = 16;

    private IReadOnlyList<string> titles = [];
    private int selected;
    private int hot = -1;
    private bool isOnClose;

    public SignTabs()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Height = Theme.FieldHeight;
        Margin = new Padding(0);
        AccessibleRole = AccessibleRole.PageTabList;
    }

    public event Action<int>? Picked;
    public event Action<int>? CloseClicked;

    /// <summary>How much of its width the tabs take up.</summary>
    public int UsedWidth => titles.Count * (TabWidth + 4);

    private bool CanClose => titles.Count > 1;

    private int TabWidth
    {
        get
        {
            if (titles.Count == 0)
                return 0;
            var wanted = titles.Max(title => Painting.Measure(title, Theme.SmallBold).Width) + 24
                + (CanClose ? CloseSize : 0);
            var room = System.Math.Max(Narrowest, Width / titles.Count - 4);
            return System.Math.Min(System.Math.Clamp(wanted, Narrowest, Widest), room);
        }
    }

    public void Show(IReadOnlyList<string> shown, int current)
    {
        (titles, selected) = (shown, current);
        AccessibleName = shown.Count == 0 ? "" : $"Biển {current + 1}: {shown[current]}";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Painting.Behind(this));
        for (var i = 0; i < titles.Count; i++)
        {
            var box = BoxOf(i);
            var isOn = i == selected;
            Painting.Box(graphics, box, isOn ? Theme.Surface : i == hot ? Theme.Surface : Theme.Sunken,
                isOn ? Theme.Accent : Theme.Border);
            var text = new Rectangle(box.X + 8, 0, box.Width - 12 - (CanClose ? CloseSize : 0), Height);
            TextRenderer.DrawText(graphics, titles[i], isOn ? Theme.SmallBold : Theme.Small, text,
                isOn ? Theme.Accent : Theme.Text, Painting.OneLine);
            if (CanClose)
            {
                Icons.Draw(graphics, IconKind.Close, CloseBox(box),
                    i == hot && isOnClose ? Theme.Problem : Theme.Muted);
            }
        }
        if (Focused && ShowFocusCues)
            Painting.FocusRing(graphics, BoxOf(selected));
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Left or Keys.Right)
            Pick(selected + (e.KeyCode == Keys.Right ? 1 : -1));
        else if (e.KeyCode == Keys.Delete && CanClose)
            CloseClicked?.Invoke(selected);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        hot = IndexAt(e.Location);
        isOnClose = hot >= 0 && CanClose && e.X >= CloseBox(BoxOf(hot)).X - 4;
        Cursor = hot >= 0 ? Cursors.Hand : Cursors.Default;
        var tip = hot < 0 ? "" : isOnClose ? "Bỏ biển này" : titles[hot];
        if (Ui.TipOf(this) != tip)
            Ui.Tip(this, tip);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hot = -1;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        var index = IndexAt(e.Location);
        if (index < 0)
            return;
        if (CanClose && e.X >= CloseBox(BoxOf(index)).X - 4)
            CloseClicked?.Invoke(index);
        else
            Pick(index);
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

    private void Pick(int index)
    {
        if (index >= 0 && index < titles.Count && index != selected)
            Picked?.Invoke(index);
    }

    private Rectangle BoxOf(int index) => new(index * (TabWidth + 4), 0, TabWidth, Height);

    private static RectangleF CloseBox(Rectangle tab) =>
        new(tab.Right - CloseSize - 6, tab.Y + (tab.Height - CloseSize) / 2f, CloseSize, CloseSize);

    private int IndexAt(Point point)
    {
        for (var i = 0; i < titles.Count; i++)
        {
            if (BoxOf(i).Contains(point))
                return i;
        }
        return -1;
    }
}
