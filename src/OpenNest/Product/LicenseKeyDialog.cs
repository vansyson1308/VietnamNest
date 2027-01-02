#nullable enable
using OpenNest.Product.Controls;
using VietnamNest.Shop.Licensing;

namespace OpenNest.Product;

/// <summary>Takes the key a shop was sent. Shows this computer's code, which the seller needs to make one.</summary>
internal sealed class LicenseKeyDialog : ShopDialog
{
    private const int KeyLines = 5;

    private readonly InputBox key = new() { Lines = KeyLines, Hint = "VN1-..." };

    protected internal override string HelpTopic => ShopHelp.License;

    /// <param name="reason">Why the dialog opened by itself, shown first; blank when the user asked for it.</param>
    public LicenseKeyDialog(string reason = "") : base("Khoá bản quyền", 560)
    {
        var copy = new LinkButton("Chép mã máy");
        copy.Click += (_, _) => WindowsShell.Copy(this, ProductLicense.Service.Computer);
        var code = Ui.Text($"Mã máy này: {ProductLicense.Service.Computer}", Theme.BodyBold);
        SetContent(Ui.Stack(Theme.Space,
            Ui.Text(reason.Length > 0 ? reason : ProductLicense.Service.Status.Text),
            Ui.Columns(Theme.Space, [1], code, copy),
            Ui.Muted("Gửi mã máy cho nơi bán để nhận khoá. Không cần mạng để nhập khoá."),
            Ui.Field("Dán khoá vào đây", key)));
        AddConfirm("Dùng khoá này");
        AddCancel("Để sau");
    }

    protected override bool Confirm()
    {
        try
        {
            ProductLicense.Service.Enter(key.Text);
            return true;
        }
        catch (LicenseException error)
        {
            key.Error = error.Message;
            return false;
        }
    }
}
