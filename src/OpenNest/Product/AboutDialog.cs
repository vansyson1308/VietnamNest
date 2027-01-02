#nullable enable
using System.Collections.Generic;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Licensing;

namespace OpenNest.Product;

/// <summary>Version, license, where the shop's data is, and who the app is built on.</summary>
internal sealed class AboutDialog : ShopDialog
{
    private readonly Label license = Ui.Text("");

    protected internal override string HelpTopic => ShopHelp.License;

    public AboutDialog(string dataFolder) : base("Giới thiệu", 560)
    {
        var rows = new List<Control>
        {
            Ui.Text($"{ProductInfo.Name} {ProductInfo.Version}", Theme.Section),
            Ui.Text("Báo giá, vật tư và file cắt cho xưởng biển quảng cáo và xưởng cắt laser."),
            Ui.Field("Bản quyền", license),
        };
        // A test copy takes no key, so it asks for none.
        if (ProductLicense.Service.Status.Kind != LicenseKind.TestCopy)
            rows.Add(LicenseRow());
        rows.Add(Ui.Field("Dữ liệu của xưởng nằm ở", Ui.Text(dataFolder)));
        if (ProductInfo.SupportLine.Length > 0)
            rows.Add(Ui.Field("Cần giúp", Ui.Text(ProductInfo.SupportLine)));
        rows.Add(FilesRow());
        rows.Add(Ui.Muted(ProductInfo.Credit + "."));
        ShowLicense();
        SetContent(Ui.Stack(Theme.Space, [.. rows]));
        CancelButton = AddConfirm("Đóng");
    }

    public static void Show(IWin32Window owner, string dataFolder)
    {
        using var dialog = new AboutDialog(dataFolder);
        dialog.ShowDialog(owner);
    }

    private Control LicenseRow()
    {
        var enter = new LinkButton("Nhập khoá bản quyền");
        enter.Click += (_, _) =>
        {
            using var dialog = new LicenseKeyDialog();
            if (dialog.ShowDialog(this) == DialogResult.OK)
                ShowLicense();
        };
        var computer = Ui.Text($"Mã máy này: {ProductLicense.Service.Computer}", Theme.BodyBold);
        return Ui.Columns(Theme.Space, [1], computer, enter);
    }

    private Control FilesRow()
    {
        var notices = new LinkButton("Giấy phép thư viện");
        notices.Click += (_, _) =>
        {
            using var dialog = new NoticesDialog();
            dialog.ShowDialog(this);
        };
        var log = new LinkButton("Mở thư mục nhật ký");
        log.Click += (_, _) => WindowsShell.OpenFolder(this, ProductInfo.LogFolder);
        return Ui.Row(Theme.Gap, notices, log);
    }

    private void ShowLicense() => license.Text = ProductLicense.Service.Status.Text;
}
