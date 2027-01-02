#nullable enable
using System.Drawing;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>The frame of every small dialog: a content area and its buttons at the lower right.</summary>
internal class ShopDialog : Form
{
    private const int ScreenMargin = 24;

    private readonly LayoutGrid frame = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    private readonly Panel room = new()
    {
        AutoScroll = true,
        Padding = new Padding(Theme.Wide),
        Margin = new Padding(0),
        Anchor = AnchorStyles.Left | AnchorStyles.Right,
    };
    private readonly FlowLayoutPanel buttons = new()
    {
        FlowDirection = FlowDirection.RightToLeft,
        Height = Theme.FieldHeight + Theme.Space * 2,
        Padding = new Padding(Theme.Space),
        Margin = new Padding(0),
        Anchor = AnchorStyles.Left | AnchorStyles.Right,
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
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        // As wide as asked and as high as the content needs, also when that changes later.
        frame.MinimumSize = frame.MaximumSize = new Size(width, 0);
        frame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        frame.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        frame.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(frame);
    }

    /// <summary>What F1 opens the guide at: unless a dialog names its own, the page it was opened from.</summary>
    protected internal virtual string HelpTopic => Owner switch
    {
        ShopWindow window => window.Shell.HelpTopic,
        ShopDialog dialog => dialog.HelpTopic,
        _ => ShopHelp.TopicOf(null),
    };

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData != Keys.F1)
            return base.ProcessCmdKey(ref msg, keyData);
        ShopHelp.Open(this, HelpTopic);
        return true;
    }

    /// <summary>
    /// Puts the content in. The window takes the height it needs; what a small screen has no room for
    /// scrolls, so the buttons can always be reached.
    /// </summary>
    protected void SetContent(Control content)
    {
        content.Dock = DockStyle.Top;
        content.Margin = new Padding(0);
        content.SizeChanged += (_, _) => FitRoom(content);
        room.Width = frame.MinimumSize.Width;
        room.Controls.Add(content);
        frame.Controls.Add(room, 0, 0);
        frame.Controls.Add(buttons, 0, 1);
        FitRoom(content);
        Load += (_, _) => FitRoom(content);
    }

    private void FitRoom(Control content)
    {
        var screen = IsHandleCreated ? Screen.FromControl(this) : Screen.PrimaryScreen;
        var height = screen?.WorkingArea.Height ?? 728;
        var most = height - SystemInformation.CaptionHeight - buttons.Height - ScreenMargin;
        room.Height = System.Math.Min(content.Height + room.Padding.Vertical, most);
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
        var button = new QuietButton(text)
        {
            Margin = new Padding(Theme.Gap, 0, 0, 0),
            DialogResult = DialogResult.Cancel
        };
        buttons.Controls.Add(button);
        CancelButton = button;
        return button;
    }

    /// <summary>A third way out, which answers No.</summary>
    protected void AddOther(string text) => buttons.Controls.Add(
        new QuietButton(text) { Margin = new Padding(Theme.Gap, 0, 0, 0), DialogResult = DialogResult.No });

    /// <summary>Checks and keeps what was typed. False leaves the dialog open.</summary>
    protected virtual bool Confirm() => true;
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
