#nullable enable
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>A few choices side by side, one of them on.</summary>
internal sealed class SegmentBar : Control
{
    private const int TextPadding = 12;
    private const int SmallestPadding = 3;

    private readonly string[] names;
    private int selected;
    private int hot = -1;

    public SegmentBar(params string[] names)
    {
        this.names = names;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Font = Theme.Small;
        Cursor = Cursors.Hand;
        Margin = new Padding(0);
        Size = GetPreferredSize(Size.Empty);
        AccessibleRole = AccessibleRole.PageTabList;
        Tell();
    }

    /// <summary>Raised when the person picks another one; never for a choice made in code.</summary>
    public event EventHandler? Picked;

    public int SelectedIndex
    {
        get => selected;
        set
        {
            selected = value;
            Tell();
            Invalidate();
        }
    }

    /// <summary>Below this names would be cut off.</summary>
    public int SmallestWidth => names.Sum(WidthOf) + 2 - names.Length * (TextPadding - SmallestPadding);

    public override Size GetPreferredSize(Size proposedSize) =>
        new(names.Sum(WidthOf) + 2, Theme.FieldHeight);

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Painting.Behind(this));
        Painting.Box(graphics, ClientRectangle, Theme.Sunken, Theme.Border);
        for (var i = 0; i < names.Length; i++)
        {
            var box = BoxOf(i);
            if (i == selected)
                Painting.Box(graphics, Rectangle.Inflate(box, -2, -2), Theme.Surface, Theme.Accent);
            var color = i == selected || i == hot ? Theme.Accent : Theme.Text;
            TextRenderer.DrawText(graphics, names[i], Theme.SmallBold, box, color,
                Painting.OneLine | TextFormatFlags.HorizontalCenter);
        }
        if (Focused && ShowFocusCues)
            Painting.FocusRing(graphics, ClientRectangle);
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Left or Keys.Right)
            Pick(selected + (e.KeyCode == Keys.Right ? 1 : -1));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        SetHot(IndexAt(e.X));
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
        Pick(IndexAt(e.X));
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
        if (index < 0 || index >= names.Length || index == selected)
            return;
        SelectedIndex = index;
        Picked?.Invoke(this, EventArgs.Empty);
    }

    private void SetHot(int index)
    {
        if (hot == index)
            return;
        hot = index;
        Invalidate();
    }

    private void Tell() => AccessibleName = names[selected];

    private static int WidthOf(string name) => Painting.Measure(name, Theme.SmallBold).Width + TextPadding;

    /// <summary>Room left over, or missing on a narrow screen, is shared evenly.</summary>
    private Rectangle BoxOf(int index)
    {
        var spare = System.Math.Max(names.Length * (SmallestPadding - TextPadding),
            Width - 2 - names.Sum(WidthOf));
        var left = 1 + names.Take(index).Sum(WidthOf) + spare * index / names.Length;
        var right = 1 + names.Take(index + 1).Sum(WidthOf) + spare * (index + 1) / names.Length;
        return new Rectangle(left, 1, right - left, Height - 2);
    }

    private int IndexAt(int x)
    {
        for (var i = 0; i < names.Length; i++)
        {
            var box = BoxOf(i);
            if (x >= box.Left && x < box.Right)
                return i;
        }
        return -1;
    }
}
