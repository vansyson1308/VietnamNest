#nullable enable
using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>
/// A text field with a rounded frame, an optional unit at the right and a red line under it that says
/// what is wrong. It grows by that line, so nothing below is covered.
/// </summary>
internal class InputBox : UserControl
{
    private const int SidePadding = 10;
    private const int ErrorGap = 4;
    private const int IconSize = 16;

    private readonly string unit;
    private string? error;
    private int fieldHeight = Theme.FieldHeight;
    private IconKind? icon;

    public InputBox(string unit = "")
    {
        this.unit = unit;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        AutoScaleMode = AutoScaleMode.None;
        Input.GotFocus += (_, _) => Invalidate();
        Input.LostFocus += (_, _) =>
        {
            Invalidate();
            // Changing the bar makes a new text window, so the old one must finish losing the focus first.
            if (IsHandleCreated)
                BeginInvoke(ShowBarWhenNeeded);
        };
        Input.TextChanged += (_, _) => ShowBarWhenNeeded();
        Input.EnabledChanged += (_, _) => Invalidate();
        Controls.Add(Input);
        Margin = new Padding(0);
        Size = new Size(160, fieldHeight);
    }

    /// <summary>The text box inside, for its events and selection.</summary>
    public TextBox Input { get; } = new()
    {
        BorderStyle = BorderStyle.None,
        Font = Theme.Body,
        BackColor = Theme.Surface,
        ForeColor = Theme.Text,
    };

    /// <summary>Gray text shown while the field is empty.</summary>
    public string Hint
    {
        get => Input.PlaceholderText;
        set => Input.PlaceholderText = value;
    }

    /// <summary>Drawn at the left inside the frame, such as the glass of a search field.</summary>
    public IconKind? Icon
    {
        set
        {
            icon = value;
            PlaceInput();
            Invalidate();
        }
    }

    /// <summary>What is wrong with the value, or null. Setting it changes the control's height.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? Error
    {
        get => error;
        set
        {
            if (error == value)
                return;
            error = value;
            Arrange();
            Invalidate();
        }
    }

    /// <summary>Several lines high, for addresses and notes.</summary>
    public int Lines
    {
        set
        {
            Input.Multiline = value > 1;
            Input.AcceptsReturn = value > 1;
            fieldHeight = value > 1 ? value * Theme.Body.Height + 16 : Theme.FieldHeight;
            Arrange();
        }
    }

    public override Size GetPreferredSize(Size proposedSize) => new(Width, HeightWithError(Width));

    [AllowNull]
    public override string Text
    {
        get => Input.Text;
        set => Input.Text = value;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Most callers name the box inside directly; then the field's own name must not replace it.
        Input.AccessibleName ??= AccessibleName ?? (Hint.Length > 0 ? Hint : null);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        PlaceInput();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        // A new width can wrap the error differently.
        if (error is not null)
            Arrange();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Input.BackColor = Enabled ? Theme.Surface : Theme.Page;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Input.Focus();
        base.OnMouseDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Painting.Behind(this));
        var frame = new Rectangle(0, 0, Width, fieldHeight);
        var border = error is not null ? Theme.Problem : Input.Focused ? Theme.Accent : Theme.FieldBorder;
        Painting.Box(graphics, frame, Input.BackColor, border);
        if (icon is { } kind)
        {
            Icons.Draw(graphics, kind, new RectangleF(SidePadding, (fieldHeight - IconSize) / 2f, IconSize, IconSize),
                Theme.Muted);
        }
        if (unit.Length > 0)
        {
            var box = new Rectangle(Width - UnitWidth() - SidePadding, 0, UnitWidth(), fieldHeight);
            TextRenderer.DrawText(graphics, unit, Theme.Small, box, Theme.Muted, Painting.OneLine);
        }
        if (error is not null)
        {
            var box = new Rectangle(0, fieldHeight + ErrorGap, Width, Height - fieldHeight - ErrorGap);
            TextRenderer.DrawText(graphics, error, Theme.Small, box, Theme.Problem, Painting.Wrapped);
        }
    }

    private int UnitWidth() => unit.Length == 0 ? 0 : Painting.Measure(unit, Theme.Small).Width;

    private int HeightWithError(int width) =>
        error is null ? fieldHeight : fieldHeight + ErrorGap + Painting.Measure(error, Theme.Small, width).Height;

    private void Arrange()
    {
        Height = HeightWithError(Width);
        PlaceInput();
    }

    private void PlaceInput()
    {
        var right = unit.Length == 0 ? SidePadding : UnitWidth() + SidePadding + 4;
        var left = icon is null ? SidePadding : SidePadding + IconSize + 6;
        var width = System.Math.Max(10, Width - left - right);
        if (Input.Multiline)
            Input.SetBounds(left, 8, width, fieldHeight - 16);
        else
            Input.SetBounds(left, (fieldHeight - Input.PreferredHeight) / 2, width, Input.PreferredHeight);
        ShowBarWhenNeeded();
    }

    /// <summary>
    /// A bar that scrolls nothing looks broken, so only text that does not fit gets one. It never comes or goes
    /// while someone types, since that would drop a letter being composed.
    /// </summary>
    private void ShowBarWhenNeeded()
    {
        if (IsDisposed || Input.Focused)
            return;
        var isTooLong = Input.Multiline
            && Painting.Measure(Input.Text, Theme.Body, Input.Width).Height > Input.Height;
        var bars = isTooLong ? ScrollBars.Vertical : ScrollBars.None;
        if (Input.ScrollBars != bars)
            Input.ScrollBars = bars;
    }
}
