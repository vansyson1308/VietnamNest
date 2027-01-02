#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Widgets;
using VietnamNest.Shop.Mockups;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Storage;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product.Pages.Mockups;

/// <summary>
/// Tries a sign on a photo of the customer's house: fit the wall, give one true length, put the sign in its
/// place, then send the picture. What was done stays with the sign when the window closes.
/// </summary>
internal sealed class MockupDialog : Form
{
    private const int SideWidth = 330;
    private const int PreviewSide = 1400;
    private const int DraggingSide = 720;
    private const int PastedSide = 2560;

    private readonly ShopSession session;
    private readonly Func<SignSpec, SignBuild> draft;
    private readonly SignBuild startBuild;
    private readonly BackgroundRead opening;
    private readonly BackgroundRead finishing;
    private readonly PreviewLoop preview;
    private readonly SegmentBar tools = new("1. Khung tường", "2. Đặt biển", "3. Vật che phía trước");
    private readonly SegmentBar light = new("Ban ngày", "Ban đêm");
    private readonly MockupCanvas canvas = new() { Dock = DockStyle.Fill };
    private readonly MockupStart start = new() { Dock = DockStyle.Fill };
    private readonly WallFields wall;
    private readonly PlaceFields place;
    private readonly CoverFields cover;
    private readonly Panel middle = new() { Dock = DockStyle.Fill, Padding = new Padding(Theme.Space) };
    private readonly Panel side = new() { Dock = DockStyle.Right, Width = SideWidth, BackColor = Theme.Surface };
    private readonly CheckBox inQuote = new()
    {
        Text = "Thêm một trang vào báo giá PDF",
        AutoSize = true,
        Margin = new Padding(0),
    };
    private readonly Toast toast = new();
    private MockupDesk? desk;
    private OpenedPreviews? photo;
    private bool isRemoved;

    private sealed record OpenedPreviews(SignMockup Mockup, PixelImage Fine, PixelImage Coarse);

    /// <param name="draft">Works the sign out again after its size changed.</param>
    public MockupDialog(ShopSession session, SignBuild build, SignMockup? mockup, Func<SignSpec, SignBuild> draft)
    {
        (this.session, this.draft, startBuild) = (session, draft, build);
        opening = new BackgroundRead(this);
        finishing = new BackgroundRead(this);
        preview = new PreviewLoop(this, canvas.Show);
        wall = new WallFields();
        place = new PlaceFields();
        cover = new CoverFields(canvas);
        Text = "Ướm biển lên ảnh";
        Font = Theme.Body;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Theme.Page;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1240, 680);
        MinimumSize = new Size(1000, 600);
        MinimizeBox = false;
        ShowIcon = false;
        ShowInTaskbar = false;
        KeyPreview = true;
        AllowDrop = true;
        Arrange();
        Listen();
        ShowState();
        if (mockup is not null)
            OpenSaved(mockup);
    }

    /// <summary>What to keep with the sign; null without a photo.</summary>
    public SignMockup? Mockup => isRemoved ? null : desk?.Mockup;

    /// <summary>The sign, in another size when the shop took that from the photo.</summary>
    public SignSpec Spec => desk?.Build.Spec ?? startBuild.Spec;

    internal MockupDesk? Desk => desk;
    internal MockupCanvas Canvas => canvas;
    internal WallFields Wall => wall;
    internal PlaceFields Place => place;
    internal SegmentBar Tools => tools;
    internal PrimaryButton SaveButton { get; } = new("Lưu ảnh gửi khách", IconKind.Save);
    internal QuietButton CopyButton { get; } = new("Chép ảnh", IconKind.Copy);
    internal QuietButton DoneButton { get; } = new("Xong");

    /// <summary>True while a photo is read or a picture is drawn; tests wait for it.</summary>
    internal bool IsWorking => opening.IsRunning || finishing.IsRunning || preview.IsRunning;

    internal void Use(MockupTool tool)
    {
        tools.SelectedIndex = (int)tool;
        ShowState();
    }

    internal void OpenPhoto(string path) => OpenPhoto(() => PhotoFiles.Open(path));

    internal void SavePicture(string path)
    {
        if (desk is null)
            return;
        var (mockup, build) = (desk.Mockup, desk.Build);
        DrawFinished(() =>
        {
            using var picture = MockupPictures.Draw(session, mockup, build, PhotoFiles.LongestSide);
            if (picture is null)
                return false;
            Write(path, PhotoFiles.ToJpeg(picture));
            return true;
        }, () => toast.Show("Đã lưu ảnh, gửi cho khách được rồi.", "Mở thư mục",
            () => Launcher.Open(this, Path.GetDirectoryName(path)!)));
    }

    protected override void OnDragEnter(DragEventArgs e)
    {
        base.OnDragEnter(e);
        e.Effect = PhotoIn(e.Data) is null ? DragDropEffects.None : DragDropEffects.Copy;
    }

    protected override void OnDragDrop(DragEventArgs e)
    {
        base.OnDragDrop(e);
        if (PhotoIn(e.Data) is { } path)
            OpenPhoto(path);
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keys)
    {
        var isTyping = ActiveField() is TextBoxBase;
        switch (keys)
        {
            case Keys.Control | Keys.V when HasPhotoToPaste():
                Paste();
                return true;
            case Keys.Control | Keys.Z when !isTyping && desk is not null:
                desk.Undo();
                return true;
            case Keys.Control | Keys.C when !isTyping && CopyButton.Enabled:
                CopyPicture();
                return true;
            case Keys.Control | Keys.S when SaveButton.Enabled:
                AskWhereToSave();
                return true;
            case Keys.Escape when !desk?.IsDragging ?? true:
                Close();
                return true;
            default:
                return base.ProcessCmdKey(ref message, keys);
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        toast.Place();
    }

    private Control? ActiveField()
    {
        var active = ActiveControl;
        while (active is ContainerControl { ActiveControl: { } inner })
            active = inner;
        return active;
    }

    private void Arrange()
    {
        var bar = Ui.Columns(Theme.Space, [1, 0], tools, light);
        tools.Anchor = AnchorStyles.Left;
        bar.Dock = DockStyle.Top;
        bar.Padding = new Padding(0, 0, 0, 12);
        middle.Controls.Add(canvas);
        middle.Controls.Add(bar);
        (bar.TabIndex, canvas.TabIndex) = (0, 1);
        var fields = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(Theme.Space) };
        foreach (var part in new Control[] { wall, place, cover })
        {
            part.Dock = DockStyle.Top;
            fields.Controls.Add(part);
        }
        side.Controls.Add(fields);
        side.Controls.Add(Footer());
        Controls.Add(middle);
        Controls.Add(side);
        Controls.Add(start);
        Controls.Add(toast);
        (middle.TabIndex, side.TabIndex) = (0, 1);
    }

    private TableLayoutPanel Footer()
    {
        var change = new LinkButton("Đổi ảnh") { Margin = new Padding(0) };
        var remove = new LinkButton("Bỏ ảnh") { Margin = new Padding(0) };
        change.Click += (_, _) => ChoosePhoto();
        remove.Click += (_, _) =>
        {
            isRemoved = true;
            Close();
        };
        Ui.Tip(CopyButton, "Chép ảnh để dán vào Zalo (Ctrl+C)");
        Ui.Tip(SaveButton, "Lưu file JPG (Ctrl+S)");
        Ui.Tip(DoneButton, "Giữ ảnh này cùng biển trong đơn");
        foreach (var button in new ShopButton[] { SaveButton, CopyButton, DoneButton })
            (button.AutoSize, button.Height, button.Margin) = (false, Theme.FieldHeight + 4, new Padding(0));
        var stack = Ui.Stack(Theme.Gap, inQuote, SaveButton,
            Ui.Columns(Theme.Gap, [1, 1], CopyButton, DoneButton), Ui.Columns(0, [1, 1], change, remove));
        SaveButton.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        stack.Dock = DockStyle.Bottom;
        stack.Padding = new Padding(Theme.Space, 12, Theme.Space, Theme.Gap);
        return stack;
    }

    private void Listen()
    {
        start.ChooseClicked += ChoosePhoto;
        start.PasteClicked += Paste;
        tools.Picked += (_, _) => ShowState();
        light.Picked += (_, _) => desk?.Edit(mockup => mockup with { IsNight = light.SelectedIndex == 1 });
        inQuote.Click += (_, _) => desk?.Edit(mockup => mockup with { IsInQuote = inQuote.Checked });
        place.MeasureClicked += () =>
        {
            Use(MockupTool.Wall);
            wall.Length.Input.Focus();
        };
        SaveButton.Click += (_, _) => AskWhereToSave();
        CopyButton.Click += (_, _) => CopyPicture();
        DoneButton.Click += (_, _) => Finish();
    }

    /// <summary>A size tried on the photo is easily forgotten, and then the quote is for another sign.</summary>
    private void Finish()
    {
        if (desk is { IsOrderSize: false } tried)
        {
            var (width, height) = tried.Size;
            if (Ui.Ask(this, $"Biển trên ảnh là {MockupText.SizeOf(width, height)}, khác cỡ trong đơn. "
                + "Đổi cỡ biển trong đơn theo ảnh?", "Đổi cỡ", "Giữ nguyên đơn"))
                tried.TakeSizeIntoOrder();
        }
        Close();
    }

    private void OpenSaved(SignMockup mockup) => Open(() =>
    {
        var image = PhotoFiles.Open(session.Photos.Read(mockup.Photo)).Image;
        return new OpenedPreviews(mockup, image.Shrink(PreviewSide), image.Shrink(DraggingSide));
    });

    private void OpenPhoto(Func<OpenedPhoto> read)
    {
        var before = desk?.Mockup;
        Open(() =>
        {
            var opened = read();
            using var picture = PhotoFiles.ToBitmap(opened.Image);
            var mockup = MockupDesk.Start(session.Photos.Add(PhotoFiles.ToJpeg(picture)), opened);
            if (before is not null)
                mockup = mockup with { IsNight = before.IsNight, Sun = before.Sun, IsInQuote = before.IsInQuote };
            return new OpenedPreviews(mockup, opened.Image.Shrink(PreviewSide), opened.Image.Shrink(DraggingSide));
        });
    }

    private void Open(Func<OpenedPreviews> read)
    {
        start.Say("Đang mở ảnh...");
        opening.Start(read, opened =>
        {
            var build = desk?.Build ?? startBuild;
            photo = opened;
            desk = new MockupDesk(opened.Mockup, build, session.Prices, draft);
            desk.Changed += ShowState;
            canvas.Show(null);
            canvas.Desk = desk;
            Use(desk.Mockup.Ruler.LengthMm is null ? MockupTool.Wall : MockupTool.Sign);
            canvas.Focus();
        }, error =>
        {
            start.Say("");
            Ui.Tell(this, error.Message);
        });
    }

    /// <summary>Shows the desk as it is now, in every part of the window.</summary>
    private void ShowState()
    {
        var hasPhoto = desk is not null;
        start.Visible = !hasPhoto;
        side.Visible = middle.Visible = hasPhoto;
        if (desk is null)
            return;
        var tool = (MockupTool)tools.SelectedIndex;
        if (canvas.Tool != tool)
            canvas.Tool = tool;
        light.SelectedIndex = desk.Mockup.IsNight ? 1 : 0;
        inQuote.Checked = desk.Mockup.IsInQuote;
        (wall.Visible, place.Visible, cover.Visible) =
            (tool == MockupTool.Wall, tool == MockupTool.Sign, tool == MockupTool.Cover);
        wall.Show(desk);
        place.Show(desk);
        cover.Show(desk);
        SaveButton.Enabled = CopyButton.Enabled = desk.View is not null && !finishing.IsRunning;
        canvas.Invalidate();
        DrawPreview();
    }

    private void DrawPreview()
    {
        var (mockup, build, look) = (desk!.Mockup, desk.Build, desk.Look);
        var image = desk.IsDragging ? photo!.Coarse : photo!.Fine;
        preview.Ask(() => PhotoFiles.ToBitmap(MockupRenderer.Render(image, mockup, build, look) ?? image));
    }

    private void ChoosePhoto()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Chọn ảnh mặt tiền khách gửi",
            Filter = $"Ảnh|{string.Join(";", PhotoFiles.Extensions.Select(extension => $"*{extension}"))}",
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            OpenPhoto(dialog.FileName);
    }

    private static string? PhotoIn(IDataObject? data) =>
        (data?.GetData(DataFormats.FileDrop) as string[])?.FirstOrDefault(PhotoFiles.IsPhoto);

    private static bool HasPhotoToPaste()
    {
        try
        {
            return Clipboard.ContainsImage() || PhotoIn(Clipboard.GetDataObject()) is not null;
        }
        catch (ExternalException)
        {
            return false;
        }
    }

    private void Paste()
    {
        try
        {
            if (PhotoIn(Clipboard.GetDataObject()) is { } path)
            {
                OpenPhoto(path);
                return;
            }
            if (Clipboard.GetImage() is not { } picture)
            {
                Ui.Tell(this, "Chưa có ảnh nào được chép. Trong Zalo, bấm chuột phải vào ảnh, chọn Sao chép hình ảnh "
                    + "rồi dán lại vào đây.");
                return;
            }
            OpenPhoto(() =>
            {
                using (picture)
                    return PhotoFiles.Open(picture);
            });
        }
        catch (ExternalException)
        {
            Ui.Tell(this, "Chưa dán được vì chương trình khác đang giữ bộ nhớ chép. Dán lại lần nữa.");
        }
    }

    private void AskWhereToSave()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Lưu ảnh gửi khách",
            Filter = "Ảnh JPG|*.jpg",
            FileName = FileNameFor(desk!),
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            SavePicture(dialog.FileName);
    }

    private static string FileNameFor(MockupDesk desk)
    {
        var name = VietnamNest.Shop.Pricing.QuoteBuilder.NameOf(desk.Build.Spec);
        var safe = string.Concat(name.Split(Path.GetInvalidFileNameChars())).Trim();
        return $"Phối cảnh {(safe.Length > 60 ? safe[..60] : safe)}{(desk.Mockup.IsNight ? " ban đêm" : "")}.jpg";
    }

    private static void Write(string path, byte[] file)
    {
        try
        {
            File.WriteAllBytes(path, file);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new ShopDataException(DataFault.Blocked,
                "Không ghi được ảnh vào chỗ đó. Chọn thư mục khác rồi lưu lại.", path, error);
        }
    }

    private void CopyPicture()
    {
        var (mockup, build) = (desk!.Mockup, desk.Build);
        Bitmap? picture = null;
        DrawFinished(() => (picture = MockupPictures.Draw(session, mockup, build, PastedSide)) is not null,
            () =>
        {
            using (picture)
                PutOnClipboard(picture!);
        });
    }

    private void PutOnClipboard(Bitmap picture)
    {
        try
        {
            Clipboard.SetImage(picture);
            toast.Show("Đã chép ảnh, dán vào Zalo để gửi khách.");
        }
        catch (ExternalException)
        {
            Ui.Tell(this, "Chưa chép được vì chương trình khác đang giữ bộ nhớ chép. Bấm lại lần nữa.");
        }
    }

    /// <summary>Draws the finished picture in the background, with the buttons off meanwhile.</summary>
    private void DrawFinished(Func<bool> draw, Action whenDone)
    {
        SaveButton.Enabled = CopyButton.Enabled = false;
        toast.Show("Đang vẽ ảnh...");
        finishing.Start(draw, isDrawn =>
        {
            SaveButton.Enabled = CopyButton.Enabled = true;
            if (isDrawn)
                whenDone();
            else
                Ui.Tell(this, "Biển đang nằm ngoài tầm nhìn của ảnh. Kéo biển về giữa khung rồi lưu lại.");
        }, error =>
        {
            SaveButton.Enabled = CopyButton.Enabled = true;
            Ui.Tell(this, error.Message);
        });
    }
}
