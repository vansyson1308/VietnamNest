#nullable enable
using System.Drawing;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>The frame of every small dialog: a content area and its buttons at the lower right.</summary>
internal class ShopDialog : Form
{
    private readonly FlowLayoutPanel buttons = new()
    {
        Dock = DockStyle.Bottom,
        FlowDirection = FlowDirection.RightToLeft,
        Height = Theme.FieldHeight + Theme.Space * 2,
        Padding = new Padding(Theme.Space, Theme.Space, Theme.Space, Theme.Space),
        BackColor = Theme.Page,
        WrapContents = false,
    };

    public ShopDialog(string title, int width = 460)
    {
        Text = title;
        Font = Theme.Body;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Theme.Surface;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowIcon = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(width, 200);
        Controls.Add(buttons);
    }

    /// <summary>Puts the content in and gives the window the height it needs.</summary>
    protected void SetContent(Control content)
    {
        content.Location = new Point(Theme.Wide, Theme.Wide);
        var width = ClientSize.Width - Theme.Wide * 2;
        content.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        content.MinimumSize = new Size(width, 0);
        content.MaximumSize = new Size(width, 0);
        Controls.Add(content);
        content.TabIndex = 0;
        buttons.TabIndex = 1;
        content.SizeChanged += (_, _) => FitHeight(content);
        FitHeight(content);
    }

    /// <summary>The button Enter presses. It closes the dialog with OK unless <see cref="Confirm"/> says no.</summary>
    protected ShopButton AddConfirm(string text, IconKind? icon = null)
    {
        var button = new PrimaryButton(text, icon) { Margin = new Padding(Theme.Gap, 0, 0, 0) };
        button.Click += (_, _) =>
        {
            if (!Confirm())
                return;
            DialogResult = DialogResult.OK;
            Close();
        };
        buttons.Controls.Add(button);
        AcceptButton = button;
        return button;
    }

    protected ShopButton AddCancel(string text = "Thôi")
    {
        var button = new QuietButton(text) { Margin = new Padding(Theme.Gap, 0, 0, 0),
            DialogResult = DialogResult.Cancel };
        buttons.Controls.Add(button);
        CancelButton = button;
        return button;
    }

    /// <summary>A third way out, which answers No.</summary>
    protected void AddOther(string text) => buttons.Controls.Add(
        new QuietButton(text) { Margin = new Padding(Theme.Gap, 0, 0, 0), DialogResult = DialogResult.No });

    /// <summary>Checks and keeps what was typed. False leaves the dialog open.</summary>
    protected virtual bool Confirm() => true;

    private void FitHeight(Control content) =>
        ClientSize = new Size(ClientSize.Width, content.Height + Theme.Wide * 2 + buttons.Height);
}

/// <summary>A message, or a question whose button names what it does.</summary>
internal sealed class MessageDialog : ShopDialog
{
    public MessageDialog(string message, string confirm, string? cancel, string? other = null) : base("VietnamNest")
    {
        SetContent(Ui.Stack(0, Ui.Text(message)));
        var button = AddConfirm(confirm);
        if (cancel is null)
            CancelButton = button;
        else
            AddCancel(cancel);
        if (other is not null)
            AddOther(other);
    }
}
