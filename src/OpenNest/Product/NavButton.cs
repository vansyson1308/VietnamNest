#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using OpenNest.Product.Controls;

namespace OpenNest.Product;

/// <summary>One line of the side bar.</summary>
internal sealed class NavButton : Button
{
    private const int IconSize = 20;
    private const int TextLeft = 46;

    private readonly IconKind icon;
    private bool isHot;
    private bool isCurrent;
    private bool isNarrow;

    public NavButton(string text, IconKind icon)
    {
        this.icon = icon;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        Text = text;
        AccessibleName = text;
        UseMnemonic = false;
        Font = Theme.Body;
        Cursor = Cursors.Hand;
        Height = 40;
        Margin = new Padding(0, 0, 0, 4);
    }

    /// <summary>True for the page on screen.</summary>
    public bool IsCurrent
    {
        get => isCurrent;
        set
        {
            isCurrent = value;
            AccessibleDescription = value ? "Đang mở" : "";
            Invalidate();
        }
    }

    /// <summary>Shows the icon only, with the name as its tooltip.</summary>
    public bool IsNarrow
    {
        get => isNarrow;
        set
        {
            isNarrow = value;
            Ui.Tip(this, value ? Text : "");
            Invalidate();
        }
    }

    public override Size GetPreferredSize(Size proposedSize) => isNarrow
        ? new Size(Height, Height)
        : new(TextLeft + Painting.Measure(Text, Theme.BodyBold).Width + Theme.Gap, Height);

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Painting.Behind(this));
        if (isCurrent || isHot)
            Painting.Box(graphics, ClientRectangle, isCurrent ? Theme.AccentSoft : Theme.Page, Color.Transparent);
        var color = isCurrent ? Theme.Accent : Theme.Text;
        var iconLeft = isNarrow ? (Width - IconSize) / 2f : 14;
        Icons.Draw(graphics, icon, new RectangleF(iconLeft, (Height - IconSize) / 2f, IconSize, IconSize),
            isCurrent ? Theme.Accent : Theme.Muted);
        if (!isNarrow)
        {
            TextRenderer.DrawText(graphics, Text, isCurrent ? Theme.BodyBold : Theme.Body,
                new Rectangle(TextLeft - 4, 0, Width - TextLeft, Height), color, Painting.OneLine);
        }
        if (Focused && ShowFocusCues)
            Painting.FocusRing(graphics, ClientRectangle);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        isHot = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        isHot = false;
        Invalidate();
        base.OnMouseLeave(e);
    }
}
