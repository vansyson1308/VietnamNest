#nullable enable
using System;
using OpenNest.Product.Controls;

namespace OpenNest.Product;

/// <summary>Tells the user an unexpected error happened, that it was written down here, and what to do.</summary>
internal sealed class ErrorDialog : ShopDialog
{
    protected internal override string HelpTopic => ShopHelp.Errors;

    /// <param name="logFile">Where the error was written, or null when it could not be.</param>
    /// <param name="mustClose">The app cannot go on after this one.</param>
    public ErrorDialog(Exception error, string? logFile, bool mustClose) : base("Có lỗi vừa xảy ra", 560)
    {
        var copy = new LinkButton("Chép nội dung lỗi");
        copy.Click += (_, _) => WindowsShell.Copy(this, error.ToString());
        var open = new LinkButton("Mở thư mục nhật ký") { Enabled = logFile is not null };
        open.Click += (_, _) => WindowsShell.OpenFolder(this, ProductInfo.LogFolder);
        SetContent(Ui.Stack(Theme.Space,
            Ui.Text(mustClose ? "App phải đóng lại. Mở lại app để làm tiếp."
                : "Việc vừa bấm chưa làm xong. Lưu đơn đang làm, rồi đóng và mở lại app.", Theme.BodyBold),
            Ui.Text(error.Message),
            Ui.Muted("Lỗi được ghi trên máy này, không gửi đi đâu. Cần giúp thì gửi file mới nhất trong "
                + "thư mục nhật ký cho người hỗ trợ."),
            Ui.Row(Theme.Gap, copy, open)));
        CancelButton = AddConfirm(mustClose ? "Đóng app" : "Làm tiếp");
    }
}
