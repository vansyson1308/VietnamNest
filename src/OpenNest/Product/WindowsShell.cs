#nullable enable
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OpenNest.Product;

/// <summary>Hands things to Windows, a folder to Explorer or a text to the clipboard, and says when it refuses.</summary>
internal static class WindowsShell
{
    /// <summary>
    /// True for a whole path. Half a path such as "Cat" would end up beside the app's own files.
    /// </summary>
    public static bool IsFolder(string text) =>
        Path.IsPathFullyQualified(text) && text.IndexOfAny(Path.GetInvalidPathChars()) < 0;

    /// <summary>Makes the folder first when there is none yet.</summary>
    public static void OpenFolder(Control owner, string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            using var opened = Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
        catch (Exception error) when (error is Win32Exception or IOException or UnauthorizedAccessException)
        {
            Ui.Tell(owner, $"Không mở được thư mục {folder}.");
        }
    }

    public static void Copy(Control owner, string text)
    {
        try
        {
            Clipboard.SetText(text);
        }
        catch (ExternalException)
        {
            Ui.Tell(owner, "Không chép được vì chương trình khác đang giữ bộ nhớ tạm. Thử lại.");
        }
    }
}
