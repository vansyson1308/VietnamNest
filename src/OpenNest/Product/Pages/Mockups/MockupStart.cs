#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using OpenNest.Product.Controls;

namespace OpenNest.Product.Pages.Mockups;

/// <summary>What the window shows before there is a photo: where to get one.</summary>
internal sealed class MockupStart : Panel
{
    private const int ContentWidth = 560;
    private const int IconSize = 56;

    private readonly TableLayoutPanel content;
    private readonly Label busy = Ui.Text("", Theme.BodyBold, Theme.Accent);
    private readonly PrimaryButton choose = new("Chọn ảnh", IconKind.Folder);
    private readonly QuietButton paste = new("Dán ảnh từ Zalo (Ctrl+V)", IconKind.Copy);

    public MockupStart()
    {
        DoubleBuffered = true;
        BackColor = Theme.Page;
        choose.Click += (_, _) => ChooseClicked?.Invoke();
        paste.Click += (_, _) => PasteClicked?.Invoke();
        content = Ui.Stack(Theme.Space, Ui.Text("Ướm biển lên ảnh mặt tiền của khách", Theme.Title),
            Ui.Text("Lấy ảnh khách gửi, khớp khung vào tường, gõ một kích thước đã biết là biển lên đúng cỡ thật. "
                + "Ảnh chụp thẳng hay chụp chéo đều được."),
            Ui.Row(Theme.Gap, choose, paste), Ui.Muted("Kéo thả file ảnh vào cửa sổ này cũng được."), busy);
        content.AutoSize = false;
        content.Width = ContentWidth;
        Controls.Add(content);
    }

    public event Action? ChooseClicked;
    public event Action? PasteClicked;

    public void Say(string text)
    {
        busy.Text = text;
        choose.Enabled = paste.Enabled = text.Length == 0;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        var height = content.GetPreferredSize(new Size(ContentWidth, 0)).Height;
        content.SetBounds((Width - ContentWidth) / 2, (Height - height + IconSize) / 2, ContentWidth, height);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Icons.Draw(e.Graphics, IconKind.Photo,
            new RectangleF(content.Left, content.Top - IconSize - Theme.Space, IconSize, IconSize), Theme.Accent);
    }
}
