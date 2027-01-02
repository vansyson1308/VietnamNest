#nullable enable
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace OpenNest.Product;

/// <summary>
/// Keeps one shop window for each data folder. Two would each keep their own unfinished work in the same
/// file, and the last to write would win. Starting the app again brings the open window forward.
/// </summary>
internal sealed class RunningCopy : IDisposable
{
    private const int AnyProcess = -1;
    private const int Restore = 9;

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private readonly Mutex mark;
    private readonly EventWaitHandle asked;
    private readonly EventWaitHandle answered;
    private RegisteredWaitHandle? waiting;

    private RunningCopy(Mutex mark, string name)
    {
        this.mark = mark;
        asked = new EventWaitHandle(false, EventResetMode.AutoReset, $"{name}-goi");
        answered = new EventWaitHandle(false, EventResetMode.AutoReset, $"{name}-dap");
    }

    /// <summary>
    /// Takes the folder for this process. When another copy has it, that one is asked to show itself and
    /// null comes back; <paramref name="isSilent"/> then tells whether it did not answer.
    /// </summary>
    public static RunningCopy? Claim(string dataFolder, out bool isSilent, TimeSpan? patience = null)
    {
        var name = NameOf(dataFolder);
        var waited = Stopwatch.StartNew();
        isSilent = false;
        while (true)
        {
            try
            {
                var mark = new Mutex(false, name, out var isFirst);
                if (isFirst)
                    return new RunningCopy(mark, name);
                using (mark)
                {
                    // A copy that is just closing does not answer and is gone a moment later.
                    if (AskToShow(name))
                        return null;
                }
            }
            catch (UnauthorizedAccessException)
            {
                // The other copy runs as administrator.
                break;
            }
            if (waited.Elapsed >= (patience ?? Patience))
                break;
        }
        isSilent = true;
        return null;
    }

    /// <summary>Brings this window forward whenever the app is started again.</summary>
    public void Show(Form window) => waiting = ThreadPool.RegisterWaitForSingleObject(asked, (_, _) =>
    {
        try
        {
            window.BeginInvoke(() =>
            {
                answered.Set();
                BringForward(window);
            });
        }
        catch (InvalidOperationException)
        {
            // It is closing; the new copy takes over.
        }
    }, null, Timeout.Infinite, executeOnlyOnce: false);

    public void Dispose()
    {
        waiting?.Unregister(null);
        asked.Dispose();
        answered.Dispose();
        mark.Dispose();
    }

    private static string NameOf(string folder)
    {
        var path = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(folder)).ToUpperInvariant();
        return $@"Local\VietnamNest-{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)))[..24]}";
    }

    private static bool AskToShow(string name)
    {
        using var asked = new EventWaitHandle(false, EventResetMode.AutoReset, $"{name}-goi");
        using var answered = new EventWaitHandle(false, EventResetMode.AutoReset, $"{name}-dap");
        // Windows lets only the program just started put a window in front, so it passes that on.
        AllowSetForegroundWindow(AnyProcess);
        asked.Set();
        return answered.WaitOne(TimeSpan.FromSeconds(1));
    }

    private static void BringForward(Form window)
    {
        if (window.WindowState == FormWindowState.Minimized)
            ShowWindow(window.Handle, Restore);
        // While a dialog is open the window itself takes no clicks.
        SetForegroundWindow(GetLastActivePopup(window.Handle));
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern IntPtr GetLastActivePopup(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr window, int command);
}
