#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>A large button with an icon, a name and one line that says what it is for.</summary>
internal sealed class TileButton : Button
{
    private const int IconSize = 40;
    private const int TextLeft = 84;

    private readonly IconKind icon;
    private readonly string detail;
    private readonly bool isPrimary;
    private bool isHot;

    public TileButton(string text, string detail, IconKind icon, bool isPrimary)
    {
        this.detail = detail;
        this.icon = icon;
        this.isPrimary = isPrimary;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        UseMnemonic = false;
        Text = text;
        AccessibleName = text;
        AccessibleDescription = detail;
        Font = Theme.Title;
        Cursor = Cursors.Hand;
        Height = 92;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Painting.Behind(this));
        var back = isPrimary ? isHot ? Theme.AccentHover : Theme.Accent : isHot ? Theme.AccentSoft : Theme.Surface;
        Painting.Box(graphics, ClientRectangle, back, isPrimary ? Color.Transparent : Theme.FieldBorder, 8);
        Icons.Draw(graphics, icon, new RectangleF(24, (Height - IconSize) / 2f, IconSize, IconSize),
            isPrimary ? Color.White : Theme.Accent);
        var width = Width - TextLeft - Theme.Space;
        var middle = Height / 2;
        TextRenderer.DrawText(graphics, Text, Font, new Rectangle(TextLeft, middle - 36, width, 38),
            isPrimary ? Color.White : Theme.Text, Painting.OneLine);
        TextRenderer.DrawText(graphics, detail, Theme.Body, new Rectangle(TextLeft + 1, middle + 4, width, 26),
            isPrimary ? Color.FromArgb(0xDD, 0xE8, 0xF3) : Theme.Muted, Painting.OneLine);
        if (Focused && ShowFocusCues)
            Painting.FocusRing(graphics, ClientRectangle, isPrimary);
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
