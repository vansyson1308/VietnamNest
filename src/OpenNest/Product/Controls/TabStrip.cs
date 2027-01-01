#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>A row of names of which one is chosen. Arrow keys move along it.</summary>
internal sealed class TabStrip : Control
{
    private const int SidePadding = 14;

    private IReadOnlyList<string> names = [];
    private int selectedIndex;
    private int hot = -1;

    public TabStrip()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Margin = new Padding(0);
        Height = Theme.FieldHeight;
        AccessibleRole = AccessibleRole.PageTabList;
    }

    /// <summary>Raised when the person chooses another name; never for a choice made in code.</summary>
    public event EventHandler? Picked;

    public int SelectedIndex
    {
        get => selectedIndex;
        set
        {
            selectedIndex = System.Math.Clamp(value, 0, System.Math.Max(0, names.Count - 1));
            AccessibleName = names.ElementAtOrDefault(selectedIndex) ?? "";
            Invalidate();
        }
    }

    /// <summary>Replaces the names and keeps the chosen place. The strip gets the width they need.</summary>
    public void SetNames(IEnumerable<string> texts)
    {
        names = texts.ToList();
        Width = names.Sum(WidthOf);
        SelectedIndex = selectedIndex;
    }

    public override Size GetPreferredSize(Size proposedSize) => new(names.Sum(WidthOf), Height);

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Left or Keys.Right)
            Pick(selectedIndex + (e.KeyCode == Keys.Right ? 1 : -1));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        Pick(IndexAt(e.X));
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

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Painting.Behind(this));
        var left = 0;
        for (var i = 0; i < names.Count; i++)
        {
            var box = new Rectangle(left, 0, WidthOf(names[i]), Height);
            var isSelected = i == selectedIndex;
            if (isSelected || i == hot)
                Painting.Box(graphics, box, isSelected ? Theme.AccentSoft : Theme.Sunken, Color.Transparent);
            if (isSelected && Focused && ShowFocusCues)
                Painting.FocusRing(graphics, box);
            TextRenderer.DrawText(graphics, names[i], isSelected ? Theme.BodyBold : Theme.Body, box,
                isSelected ? Theme.Accent : Theme.Text, Painting.OneLine | TextFormatFlags.HorizontalCenter);
            left = box.Right;
        }
    }

    private static int WidthOf(string name) => Painting.Measure(name, Theme.BodyBold).Width + SidePadding * 2;

    private int IndexAt(int x)
    {
        var right = 0;
        for (var i = 0; i < names.Count; i++)
        {
            right += WidthOf(names[i]);
            if (x < right)
                return i;
        }
        return -1;
    }

    private void Pick(int index)
    {
        if (index < 0 || index >= names.Count || index == selectedIndex)
            return;
        SelectedIndex = index;
        Picked?.Invoke(this, EventArgs.Empty);
    }

    private void SetHot(int index)
    {
        if (hot == index)
            return;
        hot = index;
        Cursor = hot >= 0 ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }
}
