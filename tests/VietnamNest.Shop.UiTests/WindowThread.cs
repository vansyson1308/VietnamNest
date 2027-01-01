using System.Runtime.ExceptionServices;

// Pages share fonts, tooltips and the screen, so they open one after another.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace VietnamNest.Shop.UiTests;

/// <summary>Runs a test on a thread that may own windows, and waits for background work there.</summary>
internal static class WindowThread
{
    public static void Run(Action test)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            Application.EnableVisualStyles();
            // A window that asks or reports something would wait for a click that never comes.
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, threadScope: true);
            OpenNest.Product.Ui.Answer = text => throw new InvalidOperationException($"Nobody answers: {text}");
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
        thread.Start();
        thread.Join();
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
