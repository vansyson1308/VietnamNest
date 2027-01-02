#nullable enable
using System;
using System.IO;
using System.Windows.Forms;
using OpenNest.Product.Controls;

namespace OpenNest.Product;

/// <summary>
/// The licenses of everything shipped with the app, read from the file the installer build writes
/// beside it (scripts/third_party_notices.py).
/// </summary>
internal sealed class NoticesDialog : ShopDialog
{
    internal const string FileName = "THIRD-PARTY-NOTICES.txt";

    public NoticesDialog() : base("Giấy phép thư viện", 760)
    {
        var notices = new TextBox
        {
            Text = ReadNotices(Path.Combine(Application.StartupPath, FileName)),
            Font = Theme.Small,
            BackColor = Theme.Surface,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Height = 440,
            AccessibleName = "Giấy phép thư viện",
        };
        SetContent(notices);
        // Windows marks the whole text when the box gets the keyboard.
        Shown += (_, _) => notices.Select(0, 0);
        CancelButton = AddConfirm("Đóng");
    }

    /// <summary>The file, or what is known without it: a copy built for development has none.</summary>
    internal static string ReadNotices(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return $"{ProductInfo.Credit}.{Environment.NewLine}{Environment.NewLine}"
                + $"Không thấy file {FileName} cạnh app. Cài lại từ bộ cài để xem đủ giấy phép.";
        }
    }
}
