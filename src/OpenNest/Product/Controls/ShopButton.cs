#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>A button's colors at rest, under the mouse and pressed.</summary>
internal sealed record ButtonLook(Color Back, Color Hover, Color Down, Color Text, Color Border)
{
    public static readonly ButtonLook Primary =
        new(Theme.Accent, Theme.AccentHover, Theme.AccentDown, Color.White, Color.Transparent);

    public static readonly ButtonLook Quiet =
        new(Theme.Surface, Theme.Sunken, Theme.Border, Theme.Text, Theme.FieldBorder);

    /// <summary>No frame: for lesser actions inside a card.</summary>
    public static readonly ButtonLook Link =
        new(Color.Transparent, Theme.AccentSoft, Theme.Border, Theme.Accent, Color.Transparent);

    public static readonly ButtonLook Danger =
        new(Theme.Surface, Theme.ProblemSoft, Theme.Border, Theme.Problem, Theme.FieldBorder);
}

/// <summary>A flat button that sizes itself to its icon and text. Use the named kinds below.</summary>
internal class ShopButton : Button
{
    private const int IconSize = 18;
    private const int SidePadding = 16;

    private bool isHot;
    private bool isDown;
    private IconKind? icon;
    private ButtonLook look;

    public ShopButton(string text, ButtonLook look, IconKind? icon = null)
    {
        this.look = look;
        this.icon = icon;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        UseMnemonic = false;
        Font = Theme.BodyBold;
        Margin = new Padding(0, 0, Theme.Gap, 0);
        Cursor = Cursors.Hand;
        Text = text;
        AccessibleName = text;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        AutoSize = true;
    }

    public ButtonLook Look
    {
        get => look;
        set
        {
            look = value;
            Invalidate();
        }
    }

    public IconKind? Icon
    {
        get => icon;
        set
        {
            icon = value;
            PerformLayout();
            Invalidate();
        }
    }

    public int ButtonHeight { get; set; } = Theme.FieldHeight;

    public override Size GetPreferredSize(Size proposedSize)
    {
        var hasText = Text.Length > 0;
        var textWidth = hasText ? Painting.Measure(Text, Font).Width : 0;
        var iconWidth = icon is null ? 0 : IconSize + (hasText ? Theme.Gap : 0);
        var padding = hasText ? SidePadding : (ButtonHeight - IconSize) / 2;
        return new Size(textWidth + iconWidth + padding * 2, ButtonHeight);
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        if (Text.Length > 0)
            AccessibleName = Text;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Painting.Behind(this));
        var back = !Enabled ? DisabledBack() : isDown ? look.Down : isHot ? look.Hover : look.Back;
        var border = Enabled ? look.Border : look.Border.A == 0 ? look.Border : Theme.Border;
        Painting.Box(graphics, ClientRectangle, back, border);
        DrawContent(graphics, Enabled ? look.Text : Theme.Disabled);
        if (Focused && ShowFocusCues)
            Painting.FocusRing(graphics, ClientRectangle, look.Text == Color.White);
    }

    private void DrawContent(Graphics graphics, Color color)
    {
        var textWidth = Text.Length > 0 ? Painting.Measure(Text, Font).Width : 0;
        var iconWidth = icon is null ? 0 : IconSize + (textWidth > 0 ? Theme.Gap : 0);
        var left = System.Math.Max(4, (Width - textWidth - iconWidth) / 2);
        if (icon is { } kind)
            Icons.Draw(graphics, kind, new RectangleF(left, (Height - IconSize) / 2f, IconSize, IconSize), color);
        if (textWidth > 0)
        {
            var box = new Rectangle(left + iconWidth, 0, System.Math.Min(textWidth, Width - left - iconWidth), Height);
            TextRenderer.DrawText(graphics, Text, Font, box, color, Painting.OneLine);
        }
    }

    private Color DisabledBack() => look.Back.A == 0 ? look.Back : Theme.Sunken;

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

    protected override void OnMouseDown(MouseEventArgs e)
    {
        isDown = e.Button == MouseButtons.Left;
        Invalidate();
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        isDown = false;
        Invalidate();
        base.OnMouseUp(e);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }
}

/// <summary>The one thing to do next on a page. Each page has one.</summary>
internal sealed class PrimaryButton : ShopButton
{
    public PrimaryButton(string text, IconKind? icon = null) : base(text, ButtonLook.Primary, icon)
    {
    }
}

internal sealed class QuietButton : ShopButton
{
    public QuietButton(string text, IconKind? icon = null) : base(text, ButtonLook.Quiet, icon)
    {
    }
}

/// <summary>A text-only button for lesser actions.</summary>
internal sealed class LinkButton : ShopButton
{
    public LinkButton(string text, IconKind? icon = null) : base(text, ButtonLook.Link, icon)
    {
    }
}

internal sealed class DangerButton : ShopButton
{
    public DangerButton(string text, IconKind? icon = null) : base(text, ButtonLook.Danger, icon)
    {
    }
}

/// <summary>A square button with only an icon; its name shows as a tooltip and to screen readers.</summary>
internal sealed class IconButton : ShopButton
{
    public IconButton(IconKind icon, string name) : base("", ButtonLook.Link, icon)
    {
        AccessibleName = name;
        Ui.Tip(this, name);
    }
}
