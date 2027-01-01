#nullable enable
using System.Reflection;
using System.Windows.Forms;
using OpenNest.Product.Controls;

namespace OpenNest.Product;

/// <summary>Version, where the shop's data is, and who the app is built on.</summary>
internal sealed class AboutDialog : ShopDialog
{
    private AboutDialog(string dataFolder) : base("Giới thiệu", 520)
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "";
        SetContent(Ui.Stack(Theme.Space,
            Ui.Text($"VietnamNest {version}", Theme.Section),
            Ui.Text("Báo giá, vật tư và file cắt cho xưởng biển quảng cáo và xưởng cắt laser."),
            Ui.Field("Dữ liệu của xưởng nằm ở", Ui.Text(dataFolder)),
            Ui.Muted("Dựa trên OpenNest, Copyright (c) 2026 AJ Isaacs, giấy phép MIT.")));
        CancelButton = AddConfirm("Đóng");
    }

    public static void Show(IWin32Window owner, string dataFolder)
    {
        using var dialog = new AboutDialog(dataFolder);
        dialog.ShowDialog(owner);
    }
}
