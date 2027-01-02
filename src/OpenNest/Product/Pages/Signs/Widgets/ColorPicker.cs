#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Model;

namespace OpenNest.Product.Pages.Signs.Widgets;

/// <summary>A row of color dots with the name of the picked one beside them.</summary>
internal sealed class ColorPicker : Control
{
    private const int Dot = 22;
    private const int Step = 28;

    private static readonly IReadOnlyList<NamedColor> Colors = SignColors.Choices;

    private int selected = -1;

    public ColorPicker()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        Margin = new Padding(0);
        Size = new Size(Step * Colors.Count, Step + 2);
    }

    public event Action<string>? Picked;

    public void Show(string name)
    {
        selected = Colors.ToList().FindIndex(color => color.Name == name);
        AccessibleName = selected < 0 ? "Màu mặt chữ" : $"Màu mặt chữ: {name}";
        Invalidate();
    }

    public override Size GetPreferredSize(Size proposedSize) => new(Step * Colors.Count, Step + 2);

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Left or Keys.Right)
            Pick(selected + (e.KeyCode == Keys.Right ? 1 : -1));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        Pick(e.X / Step);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = e.X / Step;
        var name = index < Colors.Count ? Colors[index].Name : "";
        if (Ui.TipOf(this) != name)
            Ui.Tip(this, name);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Painting.Behind(this));
        for (var i = 0; i < Colors.Count; i++)
        {
            var box = new Rectangle(i * Step + 2, 3, Dot, Dot);
            if (i == selected)
                Painting.Box(graphics, Rectangle.Inflate(box, 2, 2), Color.Transparent, Theme.Accent, Step / 2f);
            Painting.Box(graphics, Rectangle.Inflate(box, -2, -2), Colors[i].Color, Theme.FieldBorder, Dot / 2f);
        }
        if (Focused && ShowFocusCues)
            Painting.FocusRing(graphics, ClientRectangle);
    }

    private void Pick(int index)
    {
        if (index < 0 || index >= Colors.Count || index == selected)
            return;
        Show(Colors[index].Name);
        Picked?.Invoke(Colors[index].Name);
    }
}
