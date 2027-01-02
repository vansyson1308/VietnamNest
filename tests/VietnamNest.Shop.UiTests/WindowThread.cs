using System.Runtime.ExceptionServices;

// Pages share fonts, tooltips and the screen, so they open one after another.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace VietnamNest.Shop.UiTests;

/// <summary>Runs a test on a thread that may own windows, and waits for background work there.</summary>
internal static class WindowThread
{
    private static readonly TimeSpan MostTime = TimeSpan.FromMinutes(3);

    public static void Run(Action test)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            Application.EnableVisualStyles();
            // A window that asks or reports something would wait for a click that never comes.
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, threadScope: true);
            OpenNest.Product.Ui.Answer = text => throw new InvalidOperationException($"Nobody answers: {text}");
            // Without this every DoEvents takes the context away again, and awaited work would go on beside
            // the window's thread instead of on it.
            WindowsFormsSynchronizationContext.AutoInstall = false;
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            OpenNest.Product.ProductLanguage.Apply();
            try
            {
                test();
            }
            catch (Exception error)
            {
                failure = ExceptionDispatchInfo.Capture(error);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        if (!thread.Join(MostTime))
            throw new TimeoutException($"The window's thread is stuck after {MostTime}.");
        failure?.Throw();
    }

    /// <summary>Lets windows paint and background results arrive until the condition holds.</summary>
    public static void WaitUntil(Func<bool> condition, int seconds = 30)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < until, $"Still waiting after {seconds} s.");
            Application.DoEvents();
            Thread.Sleep(5);
        }
    }

    /// <summary>Lets everything already queued happen.</summary>
    public static void Settle()
    {
        for (var i = 0; i < 10; i++)
        {
            Application.DoEvents();
            Thread.Sleep(5);
        }
    }
}
