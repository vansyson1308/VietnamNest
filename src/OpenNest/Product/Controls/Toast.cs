#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>
/// A short word at the bottom of the window after something was done, with one optional action such as
/// "Hoàn tác". It goes away by itself.
/// </summary>
internal sealed class Toast : Control
{
    private const int SidePadding = 16;
    private const int ToastHeight = 48;

    private static readonly Color Back = Color.FromArgb(0x1F, 0x29, 0x37);
    private static readonly ButtonLook OnDark = new(Back, Color.FromArgb(0x37, 0x41, 0x51),
        Color.FromArgb(0x4B, 0x55, 0x63), Color.FromArgb(0xFF, 0xC4, 0x85), Color.Transparent);

    private readonly System.Windows.Forms.Timer timer = new();
    private readonly ShopButton button = new("", OnDark) { Visible = false };
    private Action? action;

    public Toast()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer,
            true);
        BackColor = Back;
        Visible = false;
        Height = ToastHeight;
        AccessibleRole = AccessibleRole.Alert;
        Controls.Add(button);
        button.Click += (_, _) => Act();
        timer.Tick += (_, _) => GoAway();
    }

    public void Show(string text, string? actionText = null, Action? onAction = null)
    {
        Text = text;
        AccessibleName = text;
        action = onAction;
        button.Text = actionText ?? "";
        button.Visible = onAction is not null;
        Place();
        Visible = true;
        BringToFront();
        timer.Stop();
        timer.Interval = onAction is null ? 3500 : 8000;
        timer.Start();
    }

    /// <summary>Centers it at the bottom of its parent.</summary>
    public void Place()
    {
        if (Parent is not { } parent)
            return;
        var actionWidth = action is null ? 0 : button.GetPreferredSize(Size.Empty).Width + Theme.Gap;
        var width = System.Math.Min(parent.ClientSize.Width - 48,
            Painting.Measure(Text, Theme.Body).Width + SidePadding * 2 + actionWidth);
        SetBounds((parent.ClientSize.Width - width) / 2, parent.ClientSize.Height - ToastHeight - 24, width,
            ToastHeight);
        button.Location = new Point(Width - actionWidth, (Height - button.Height) / 2);
        using var path = Painting.Rounded(new RectangleF(0, 0, Width, Height), 8);
        Region = new System.Drawing.Region(path);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Back);
        var right = action is null ? SidePadding : Width - button.Left;
        var box = new Rectangle(SidePadding - 3, 0, Width - SidePadding - right + 6, Height);
        TextRenderer.DrawText(e.Graphics, Text, Theme.Body, box, Color.White, Painting.OneLine);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            timer.Dispose();
        base.Dispose(disposing);
    }

    private void Act()
    {
        var run = action;
        GoAway();
        run?.Invoke();
    }

    private void GoAway()
    {
        timer.Stop();
        action = null;
        Visible = false;
    }
}
