using System.ComponentModel;
using System.Drawing;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using OpenNest.Controls;

namespace OpenNest.WinForms.Tests.Controls;

/// <summary>Lays split windows out on a desktop that is never shown, as the help captures do.</summary>
public class SteadySplitContainerTests
{
    private const uint AllAccess = 0x10000000;

    [Fact]
    public void Opens_And_Resizes_On_A_Desktop_Nobody_Sees() => OnHiddenDesktop(() =>
    {
        using var form = new Form { ClientSize = new Size(600, 400) };
        using var split = new SteadySplitContainer { Dock = DockStyle.Fill, SplitterWidth = 6 };
        var inside = new Panel { Dock = DockStyle.Fill };
        split.Panel2.Controls.Add(inside);
        form.Controls.Add(split);
        form.Show();
        form.ClientSize = new Size(900, 500);
        Application.DoEvents();

        Assert.Equal(new Size(900, 500), split.Size);
        Assert.Equal(split.Panel1.Right + split.SplitterWidth, split.Panel2.Left);
        Assert.Equal(900, split.Panel2.Right);
        Assert.Equal(split.Panel2.Size, inside.Size);
    });

    [Fact]
    public void Probe_Plain_Opens_And_Resizes_On_A_Desktop_Nobody_Sees() => OnHiddenDesktop(() =>
    {
        using var form = new Form { ClientSize = new Size(600, 400) };
        using var split = new SplitContainer { Dock = DockStyle.Fill, SplitterWidth = 6 };
        var inside = new Panel { Dock = DockStyle.Fill };
        split.Panel2.Controls.Add(inside);
        form.Controls.Add(split);
        form.Show();
        form.ClientSize = new Size(900, 500);
        Application.DoEvents();

        Assert.Equal(new Size(900, 500), split.Size);
        Assert.Equal(split.Panel1.Right + split.SplitterWidth, split.Panel2.Left);
        Assert.Equal(900, split.Panel2.Right);
        Assert.Equal(split.Panel2.Size, inside.Size);
    });

    private static void OnHiddenDesktop(Action body)
    {
        ExceptionDispatchInfo? failure = null;
        var desktop = CreateDesktop($"test-{Guid.NewGuid():N}", null, IntPtr.Zero, 0, AllAccess, IntPtr.Zero);
        Assert.NotEqual(IntPtr.Zero, desktop);
        var thread = new Thread(() =>
        {
            try
            {
                if (!SetThreadDesktop(desktop))
                    throw new Win32Exception();
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                body();
            }
            catch (Exception error)
            {
                failure = ExceptionDispatchInfo.Capture(error);
            }
        })
        {
            IsBackground = true,
        };
        // Not an STA thread: COM gives those a window at once, and then the desktop can no longer be changed.
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromMinutes(1)), "The window did not open.");
        CloseDesktop(desktop);
        failure?.Throw();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateDesktop(string name, string? device, IntPtr mode, uint flags, uint access,
        IntPtr security);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetThreadDesktop(IntPtr desktop);

    [DllImport("user32.dll")]
    private static extern bool CloseDesktop(IntPtr desktop);
}
