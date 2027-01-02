#nullable enable
using System;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Widgets;
using VietnamNest.Shop.Mockups;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Mockups;

/// <summary>Step one: where the wall is on the photo and how large it is.</summary>
internal sealed class WallFields : StackGrid
{
    private readonly Label result = Ui.Text("", Theme.BodyBold);
    private readonly Label otherLabel = Ui.Text("", Theme.Small, Theme.Muted);
    private readonly Label clash = Ui.Text("Số này không khớp với thước. Xem lại hai số đo.", Theme.Small,
        Theme.Problem);
    private readonly NumberBox other = new("mm", 50, 100_000, 0) { MayBeEmpty = true };
    private readonly CheckBox hidesOld = new()
    {
        Text = "Xoá biển cũ trong khung",
        AutoSize = true,
        Margin = new Padding(0),
    };
    private MockupDesk? desk;

    public WallFields()
    {
        other.AccessibleName = "Cạnh kia của khung";
        clash.Visible = false;
        Fill(Theme.Gap, Ui.Section("Khớp khung vào tường"),
            Ui.Muted("Kéo 4 góc xanh vào mảng tường hoặc biển cũ. Cạnh khung chạy song song mép cửa, mép mái."),
            Ui.Section("Một kích thước đã biết"),
            Ui.Muted("Kéo hai đầu thước cam vào thứ đã đo, ví dụ bề ngang cửa, rồi gõ độ dài thật."),
            Ui.Field("Thước cam dài thật", Length), result,
            Ui.Stack(4, otherLabel, other), clash, hidesOld);
        Length.ValueChanged += (_, _) =>
        {
            if (Length.IsValid)
                desk?.SetLength(Length.Value);
        };
        other.ValueChanged += (_, _) =>
        {
            if (other.IsValid && desk is not null)
                clash.Visible = !desk.SetOtherSide(other.Value);
        };
        hidesOld.Click += (_, _) => desk?.Edit(mockup => mockup with { HidesOldSign = hidesOld.Checked });
    }

    public NumberBox Length { get; } = new("mm", 50, 100_000, 0) { MayBeEmpty = true, Hint = "ví dụ 3600" };

    public NumberBox OtherSide => other;

    public void Show(MockupDesk shown)
    {
        desk = shown;
        var mockup = shown.Mockup;
        result.Text = MockupText.FrameOf(shown);
        result.ForeColor = shown.IsToScale ? Theme.Good : Theme.Warning;
        if (Length.Value != mockup.Ruler.LengthMm && Length.IsValid)
            Length.Value = mockup.Ruler.LengthMm;
        var isLevel = shown.View?.IsLevel(mockup.Ruler) ?? true;
        otherLabel.Text = isLevel ? "Khung cao thật, nếu số trên lệch" : "Khung ngang thật, nếu số trên lệch";
        other.Enabled = shown.IsToScale;
        other.Hint = shown.View is { IsToScale: true } view
            ? PriceText.Number(isLevel ? view.HeightMm : view.WidthMm, 0) : "tự tính";
        if (mockup.FrameAspect is null && !other.Input.Focused && other.Value is not null)
            other.Value = null;
        if (mockup.FrameAspect is null && other.Value is null)
            clash.Visible = false;
        hidesOld.Checked = mockup.HidesOldSign;
    }
}

/// <summary>Step two: where the sign hangs, how large it is and where the light comes from.</summary>
internal sealed class PlaceFields : StackGrid
{
    private readonly Label size = Ui.Text("", Theme.Section);
    private readonly Label scale = Ui.Text("", Theme.Small);
    private readonly Label guess = Ui.Text("Chưa có kích thước thật, cỡ biển trên ảnh chỉ là ước chừng.",
        Theme.Small, Theme.Warning);
    private readonly LinkButton measure = new("Gõ một kích thước thật", IconKind.Edit);
    private readonly LinkButton restore = new("Về cỡ trong đơn", IconKind.Undo);
    private readonly LinkButton center = new("Đặt giữa khung", IconKind.Fit);
    private readonly SegmentBar sun = new("Nắng trái", "Nắng phải", "Trời râm");
    private readonly Label sunLabel = Ui.Section("Ánh sáng");
    private readonly Label unlit = Ui.Muted("Kiểu chữ này không có đèn, ban đêm phải có đèn rọi bên ngoài.");
    private MockupDesk? desk;

    public PlaceFields()
    {
        Fill(Theme.Gap, Ui.Section("Đặt biển"),
            Ui.Muted("Kéo biển tới chỗ treo. Kéo một góc để phóng to, thu nhỏ."), size, scale, TakeSize, restore,
            guess, measure, center, sunLabel, sun, unlit);
        TakeSize.Click += (_, _) => desk?.TakeSizeIntoOrder();
        restore.Click += (_, _) => desk?.BackToOrderSize();
        center.Click += (_, _) => desk?.CenterSign();
        measure.Click += (_, _) => MeasureClicked?.Invoke();
        sun.Picked += (_, _) => desk?.Edit(mockup => mockup with { Sun = (Sunlight)sun.SelectedIndex });
    }

    /// <summary>The person wants to give a true length, which is done in step one.</summary>
    public event Action? MeasureClicked;

    public QuietButton TakeSize { get; } = new("Đổi cỡ biển trong đơn");

    public void Show(MockupDesk shown)
    {
        desk = shown;
        var (width, height) = shown.Size;
        size.Text = MockupText.SizeOf(width, height);
        scale.Text = MockupText.ScaleOf(shown);
        scale.ForeColor = shown.IsOrderSize ? Theme.Muted : Theme.Warning;
        TakeSize.Visible = restore.Visible = !shown.IsOrderSize;
        guess.Visible = measure.Visible = !shown.IsToScale;
        sun.SelectedIndex = (int)shown.Mockup.Sun;
        sun.Visible = sunLabel.Visible = !shown.Mockup.IsNight;
        unlit.Visible = shown.Mockup.IsNight && shown.Look.Lighting == Lighting.None;
    }
}

/// <summary>Step three, only when something hangs in front of the wall.</summary>
internal sealed class CoverFields : StackGrid
{
    // Shares of the photo's longer side.
    private static readonly double[] Sizes = [0.006, 0.014, 0.035];

    private readonly SegmentBar kinds = new("Dây, cành nhỏ", "Cả vùng tô");
    private readonly SegmentBar sizes = new("Nhỏ", "Vừa", "To");
    private readonly LinkButton undo = new("Bỏ nét cuối", IconKind.Undo);
    private readonly LinkButton clear = new("Bỏ hết", IconKind.Trash);
    private readonly MockupCanvas canvas;
    private MockupDesk? desk;

    public CoverFields(MockupCanvas canvas)
    {
        this.canvas = canvas;
        sizes.SelectedIndex = 1;
        Fill(Theme.Gap, Ui.Section("Vật che phía trước"),
            Ui.Muted("Dây điện, cành cây đứng trước biển? Tô lên chúng để chúng hiện lại phía trước chữ."),
            kinds, Ui.Muted("Cỡ cọ"), sizes, Ui.Row(Theme.Gap, undo, clear));
        kinds.Picked += (_, _) => Prepare();
        sizes.Picked += (_, _) => Prepare();
        undo.Click += (_, _) => desk?.RemoveLastCover();
        clear.Click += (_, _) => desk?.RemoveCovers();
    }

    public void Show(MockupDesk shown)
    {
        desk = shown;
        undo.Enabled = clear.Enabled = shown.Mockup.Covers.Count > 0;
        Prepare();
    }

    private void Prepare()
    {
        if (desk is null)
            return;
        canvas.BrushKeepsAll = kinds.SelectedIndex == 1;
        canvas.BrushRadius = Sizes[sizes.SelectedIndex]
            * System.Math.Max(desk.Mockup.PhotoWidth, desk.Mockup.PhotoHeight);
        canvas.Invalidate();
    }
}
