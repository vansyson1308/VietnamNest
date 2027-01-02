#nullable enable
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace OpenNest.Product;

/// <summary>Opens files and folders in whatever program Windows uses for them.</summary>
internal static class Launcher
{
    /// <summary>Replaced by tests, which must not start other programs.</summary>
    internal static Action<string> Start { get; set; } = path =>
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();

    /// <summary>Opens a file; without a program for it, says where the file is.</summary>
    public static void Open(Control owner, string path)
    {
        try
        {
            Start(path);
        }
        catch (Exception error) when (error is Win32Exception or FileNotFoundException)
        {
            Ui.Tell(owner, $"Máy này chưa có chương trình mở được {Path.GetFileName(path)}.\n\nFile nằm ở {path}");
        }
    }
}
