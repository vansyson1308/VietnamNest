#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Signs.Widgets;

/// <summary>One line of lettering: what it says, its font and how high its capitals are.</summary>
internal sealed class LineEditor : UserControl
{
    private const int HeightWidth = 112;

    private readonly TextField text = new("Gõ tên biển, ví dụ CÀ PHÊ AN");
    private readonly FontField font;
    private readonly NumberBox height = new("mm", 30, 5000, 1) 
    {
        Width = HeightWidth,
        Step = 10,
        ReturnsToLastGood = true,
    };
    private readonly IconButton remove = new(IconKind.Close, "Bỏ dòng này");
    private bool canRemove;

    public LineEditor(FontShelf shelf, int number)
    {
        AutoScaleMode = AutoScaleMode.None;
        font = new FontField(shelf);
        Margin = new Padding(0);
        text.Input.AccessibleName = $"Chữ dòng {number}";
        height.Input.AccessibleName = $"Cao chữ dòng {number}";
        Ui.Tip(height.Input, "Chiều cao chữ in hoa không tính dấu, ví dụ chữ H");
        Controls.AddRange([text, remove, font, height]);
        for (var i = 0; i < Controls.Count; i++)
            Controls[i].TabIndex = i;
        text.ValueChanged += (_, _) => Edited?.Invoke(line => line with { Text = text.Input.Text }, "text");
        height.ValueChanged += (_, _) =>
        {
            if (height.Value is { } mm)
                Edited?.Invoke(line => line with { CapHeightMm = mm }, "height");
        };
        font.Picked += picked => Edited?.Invoke(line => line with { Font = picked }, null);
        remove.Click += (_, _) => RemoveClicked?.Invoke(this, EventArgs.Empty);
        height.SizeChanged += (_, _) => Arrange();
        Arrange();
    }

    /// <summary>A change to the line, with the name of the box when it was typed.</summary>
    public event Action<Func<SignLine, SignLine>, string?>? Edited;
    public event EventHandler? RemoveClicked;

    public TextBox TextBox => text.Input;
    public NumberBox HeightBox => height;
    public FontField FontField => font;

    public void Show(SignLine line, bool removable)
    {
        canRemove = removable;
        if (text.Input.Text != line.Text)
            text.Fill(line.Text);
        if (height.Value != line.CapHeightMm && (!height.Input.Focused || height.Value is not null))
            height.Value = line.CapHeightMm;
        font.Show(line.Font, line.Text);
        remove.Visible = removable;
        Arrange();
    }

    public override Size GetPreferredSize(Size proposedSize) => new(Width, WantedHeight);

    private int WantedHeight => Theme.FieldHeight + Theme.Gap + System.Math.Max(Theme.FieldHeight, height.Height);

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        Arrange();
    }

    private void Arrange()
    {
        if (font is null || remove is null)
            return;
        var textWidth = Width - (canRemove ? Theme.FieldHeight + 4 : 0);
        text.SetBounds(0, 0, textWidth, Theme.FieldHeight);
        remove.SetBounds(textWidth + 4, 0, Theme.FieldHeight, Theme.FieldHeight);
        var second = Theme.FieldHeight + Theme.Gap;
        font.SetBounds(0, second, Width - HeightWidth - Theme.Gap, Theme.FieldHeight);
        height.SetBounds(Width - HeightWidth, second, HeightWidth, height.Height);
        if (Height != WantedHeight)
            Height = WantedHeight;
    }
}
