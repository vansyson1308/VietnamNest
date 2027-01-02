#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using VietnamNest.Shop.Support;

namespace OpenNest.Product;

/// <summary>
/// The last stop for an error no window handled: writes it to this computer's log and tells the
/// user in Vietnamese what to do, instead of Windows' own error box.
/// </summary>
internal static class CrashGuard
{
    private static int isShowing;

    public static ErrorLog Log { get; } = new(ProductInfo.LogFolder, ProductInfo.Version);

    /// <summary>Call it before the first window is created.</summary>
    public static void Start()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Report(e.Exception, "Đang dùng cửa sổ", mustClose: false);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Report(e.ExceptionObject as Exception ?? new InvalidOperationException($"{e.ExceptionObject}"),
                "Việc chạy nền", mustClose: e.IsTerminating);
        TaskScheduler.UnobservedTaskException += (_, e) => Log.WriteAbandoned(e.Exception, "Việc chạy nền bị bỏ dở");
    }

    /// <summary>Writes the error and shows it. An error while one is shown is only written.</summary>
    internal static void Report(Exception error, string doing, bool mustClose)
    {
        var path = Log.Write(error, doing);
        if (Interlocked.Exchange(ref isShowing, 1) == 1)
            return;
        try
        {
            OnWindowThread(() =>
            {
                using var dialog = new ErrorDialog(error, path, mustClose);
                dialog.ShowDialog();
            });
        }
        catch (Exception failure)
        {
            // Out of memory or window handles: Windows' own box may still come up.
            Log.Write(failure, "Hiện thông báo lỗi");
            MessageBox.Show(error.Message, ProductInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            Volatile.Write(ref isShowing, 0);
        }
    }

    /// <summary>A thread of the pool cannot hold a window whose buttons use the clipboard.</summary>
    private static void OnWindowThread(Action show)
    {
        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
        {
            show();
            return;
        }
        var thread = new Thread(() => show());
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
    }
}
