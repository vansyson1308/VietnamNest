using OpenNest.Product;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Signs;
using Region = VietnamNest.Shop.Shapes.Region;

namespace VietnamNest.Shop.UiTests;

public sealed class ControlTests
{
    [Fact]
    public void MoneyBox_Groups_Digits_While_Typing() => WindowThread.Run(() =>
    {
        using var box = new MoneyBox();
        var changes = 0;
        box.ValueChanged += (_, _) => changes++;
        Type(box.Input, "1500000");
        Assert.Equal("1.500.000", box.Input.Text);
        Assert.Equal(1_500_000, box.Value);
        Assert.Equal(7, changes);
        Delete(box.Input);
        Assert.Equal("150.000", box.Input.Text);
        Delete(box.Input);
        Assert.Equal("15.000", box.Input.Text);
    });

    [Fact]
    public void MoneyBox_Waits_For_The_Unit_Of_A_Decimal() => WindowThread.Run(() =>
    {
        using var box = new MoneyBox();
        Type(box.Input, "1.5");
        Assert.Null(box.Error);
        Assert.Null(box.Value);
        Type(box.Input, "tr");
        Assert.Equal(1_500_000, box.Value);
        box.Value = null;
        Type(box.Input, "abc");
        Assert.NotNull(box.Error);
    });

    [Fact]
    public void NumberBox_Says_What_Is_Out_Of_Range() => WindowThread.Run(() =>
    {
        using var box = new NumberBox("mm", 10, 100) { Width = 200 };
        var height = box.Height;
        Type(box.Input, "12,5");
        Assert.Equal(12.5, box.Value);
        box.Input.SelectAll();
        Type(box.Input, "500");
        Assert.Null(box.Value);
        Assert.Equal("Lớn nhất là 100 mm", box.Error);
        Assert.True(box.Height > height);
        box.Value = 20;
        Assert.Null(box.Error);
        Assert.Equal(height, box.Height);
    });

    [Fact]
    public void InputBox_Has_A_Bar_Only_For_Text_That_Does_Not_Fit() => WindowThread.Run(() =>
    {
        using var box = new InputBox { Width = 200, Lines = 2 };
        Assert.Equal(ScrollBars.None, box.Input.ScrollBars);
        box.Text = "một\r\nhai\r\nba\r\nbốn";
        Assert.Equal(ScrollBars.Vertical, box.Input.ScrollBars);
        box.Text = "một";
        Assert.Equal(ScrollBars.None, box.Input.ScrollBars);
    });

    [Fact]
    public void ShapeView_Picks_The_Shape_Under_The_Mouse_And_Not_Its_Hole() => WindowThread.Run(() =>
    {
        var ring = Region.Rectangle(0, 0, 100, 100).Subtract(Region.Rectangle(25, 25, 50, 50));
        using var view = new ShapeView();
        using var stage = new Stage(view, new Size(400, 400));
        view.Show([new ViewShape { Area = ring, Tag = "ring", Fill = Theme.AccentSoft }]);
        object? clicked = "none";
        view.ShapeClicked += tag => clicked = tag;
        Click(view, view.Map.ToScreen(10, 50));
        Assert.Equal("ring", clicked);
        Click(view, view.Map.ToScreen(50, 50));
        Assert.Null(clicked);
    });

    [Fact]
    public void BusyBar_Stops_Work_And_Hides() => WindowThread.Run(() =>
    {
        using var bar = new BusyBar();
        using var stage = new Stage(bar, new Size(400, 52));
        var work = bar.RunAsync("Đang xếp tấm", async (progress, cancel) =>
        {
            progress.Report(new BusyNote("Tấm 1", 0.5));
            await Task.Delay(Timeout.Infinite, cancel);
            return 1;
        });
        Assert.True(bar.IsBusy);
        WindowThread.Settle();
        stage.Shoot("control-busybar");
        bar.Stop();
        WindowThread.WaitUntil(() => work.IsCompleted);
        Assert.Equal(0, work.Result);
        Assert.False(bar.IsBusy);
    });

    [Fact]
    public void Toast_Offers_To_Take_A_Step_Back() => WindowThread.Run(() =>
    {
        using var holder = new Panel();
        var toast = new Toast();
        holder.Controls.Add(toast);
        using var stage = new Stage(holder, new Size(700, 120));
        var undone = false;
        toast.Show("Đã xoá đơn BG-2701-003", "Hoàn tác", () => undone = true);
        stage.Shoot("control-toast");
        toast.Find<ShopButton>("Hoàn tác").PerformClick();
        Assert.True(undone);
        Assert.False(toast.Visible);
    });

    [Fact]
    public void Every_Control_Is_Clean_Side_By_Side() => WindowThread.Run(() =>
    {
        var wrong = new NumberBox("mm", 10, 100);
        wrong.Input.Text = "500";
        var choice = new ChoiceBox();
        choice.SetItems(["Mica trắng sữa 3 mm", "Formex 5 mm"], text => text);
        choice.SelectedIndex = 0;
        var notices = new NoticeList();
        notices.Show(
        [
            new Notice(NoticeLevel.Info, "Chữ cao 300 mm, thành 60 mm."),
            new Notice(NoticeLevel.Warning,
                "Nét chữ Ế, Ơ hẹp 11 mm, khó đặt LED. Tăng chiều cao lên 420 mm hoặc đổi font nét đậm hơn."),
            new Notice(NoticeLevel.Problem, "Chưa chọn font chữ."),
        ]);
        var tabs = new TabStrip();
        tabs.SetNames(["Mặt trước", "Đáy và LED", "Tấm"]);
        var content = Ui.Stack(Theme.Space,
            Ui.Section("Điều khiển chung"), Ui.Row(0, tabs),
            Ui.Row(Theme.Gap, new PrimaryButton("Lưu và in báo giá", IconKind.Print),
                new QuietButton("Nhân bản", IconKind.Copy),
                new LinkButton("Xem hết", IconKind.Right), new DangerButton("Xoá", IconKind.Trash),
                new IconButton(IconKind.Fit, "Vừa khung"), new PrimaryButton("Đang tắt") { Enabled = false }),
            Ui.Columns(Theme.Space, [1, 1, 1], Ui.Field("Cao chữ", new NumberBox("mm") { Value = 300 }),
                Ui.Field("Nhập sai", wrong), Ui.Field("Giá", new MoneyBox { Value = 1_500_000 })),
            Ui.Columns(Theme.Space, [1, 1], Ui.Field("Vật liệu", choice),
                Ui.Field("Ghi chú", new TextField("Chưa có", 3))),
            notices);
        using var stage = new Stage(content, new Size(820, 560));
        stage.Shoot("control-all");
        LayoutCheck.AssertClean(content);
    });

    /// <summary>Puts characters in at the cursor one by one, as a keyboard does.</summary>
    private static void Type(TextBox box, string text)
    {
        foreach (var character in text)
            box.SelectedText = character.ToString();
    }

    private static void Delete(TextBox box)
    {
        box.Select(box.TextLength - 1, 1);
        box.SelectedText = "";
    }

    private static void Click(Control control, PointF at)
    {
        var place = (nint)(((int)at.Y << 16) | ((int)at.X & 0xFFFF));
        SendMessage(control.Handle, 0x0201, 1, place);
        SendMessage(control.Handle, 0x0202, 0, place);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern nint SendMessage(nint window, int message, nint wParam, nint lParam);
}
