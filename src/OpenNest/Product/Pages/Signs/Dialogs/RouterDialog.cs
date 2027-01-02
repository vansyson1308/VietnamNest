#nullable enable
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Widgets;
using VietnamNest.Shop.Cutting.Export;

namespace OpenNest.Product.Pages.Signs.Dialogs;

/// <summary>Bit, depth and speed for a G-code file. Z0 has no default: a wrong guess cuts the table.</summary>
internal sealed class RouterDialog : ShopDialog
{
    private readonly SegmentBar zero;
    private readonly NumberBox thickness = new("mm", 0.3, 100);
    private readonly NumberBox bit = new("mm", 0.5, 30, 3);
    private readonly NumberBox through = new("mm", 0, 5);
    private readonly NumberBox pass = new("mm", 0.1, 30);
    private readonly NumberBox feed = new("mm/ph", 50, 20_000, 0);
    private readonly NumberBox plunge = new("mm/ph", 20, 5000, 0);
    private readonly NumberBox speed = new("v/ph", 1000, 60_000, 0);
    private readonly NumberBox tabs = new("cầu", 0, 20, 0);
    private readonly NumberBox safe = new("mm", 1, 100, 1);
    private readonly RouterSettings before;

    protected internal override string HelpTopic => ShopHelp.Router;

    /// <param name="wasAsked">True when the shop has said before where it sets Z0.</param>
    public RouterDialog(string material, RouterSettings settings, bool wasAsked) : base($"Dao cắt {material}", 560)
    {
        before = settings;
        zero = new SegmentBar("Chưa chọn", "Mặt trên tấm", "Mặt bàn máy")
        {
            SelectedIndex = !wasAsked ? 0 : settings.Zero == RouterZero.SheetTop ? 1 : 2,
        };
        thickness.Value = settings.ThicknessMm;
        bit.Value = settings.ToolDiameterMm;
        through.Value = settings.ThroughMm;
        pass.Value = settings.DepthPerPassMm;
        feed.Value = settings.FeedMmPerMinute;
        plunge.Value = settings.PlungeMmPerMinute;
        speed.Value = settings.SpindleRpm;
        tabs.Value = settings.TabsPerPart;
        safe.Value = settings.SafeHeightMm;
        SetContent(Ui.Stack(Theme.Space,
            Ui.Field("Thợ đặt Z0 ở đâu", zero),
            Row(Ui.Field("Tấm dày", thickness), Ui.Field("Đường kính dao", bit), Ui.Field("Cắt quá đáy", through)),
            Row(Ui.Field("Sâu mỗi lớp", pass), Ui.Field("Tốc độ cắt", feed), Ui.Field("Tốc độ xuống dao", plunge)),
            Row(Ui.Field("Vòng quay", speed), Ui.Field("Cầu nối mỗi chi tiết", tabs), Ui.Field("Nhấc dao cao", safe)),
            Ui.Muted("Đây là số để bắt đầu thử. Cắt thử trên mẩu thừa rồi chỉnh theo máy và dao của xưởng.")));
        AddConfirm("Xong");
        AddCancel();
    }

    public RouterSettings Settings => before with
    {
        Zero = zero.SelectedIndex == 2 ? RouterZero.TableTop : RouterZero.SheetTop,
        ThicknessMm = thickness.Value!.Value,
        ToolDiameterMm = bit.Value!.Value,
        ThroughMm = through.Value!.Value,
        DepthPerPassMm = pass.Value!.Value,
        FeedMmPerMinute = feed.Value!.Value,
        PlungeMmPerMinute = plunge.Value!.Value,
        SpindleRpm = (int)speed.Value!.Value,
        TabsPerPart = (int)tabs.Value!.Value,
        SafeHeightMm = safe.Value!.Value,
    };

    protected override bool Confirm()
    {
        if (zero.SelectedIndex == 0)
        {
            Ui.Tell(this, "Chọn chỗ thợ đặt Z0: mặt trên tấm hay mặt bàn máy. Chọn sai dao sẽ cắt vào bàn.");
            return false;
        }
        foreach (var box in new[] { thickness, bit, through, pass, feed, plunge, speed, tabs, safe })
        {
            if (!box.IsValid)
                return false;
        }
        return true;
    }

    private static Control Row(params Control[] fields) =>
        Ui.Columns(Theme.Gap, [1, 1, 1], fields);
}
