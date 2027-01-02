using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using OpenNest.Product;

// Pages share fonts, tooltips and the screen, so they open one after another.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace VietnamNest.Shop.UiTests;

/// <summary>Runs a test on a thread that may own windows, and waits for background work there.</summary>
internal static class WindowThread
{
    private const int LongestSeconds = 90;

    /// <summary>Handled since the last pause.</summary>
    [ThreadStatic]
    private static int messages;

    /// <summary>What failed while windows handled messages, where a test cannot catch it.</summary>
    [ThreadStatic]
    private static Exception? crash;

    /// <summary>The last place a test waited at, to say where one got stuck.</summary>
    private static string lastWait = "";

    public static void Run(Action test)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                Prepare();
                test();
                ThrowCrash();
            }
            catch (Exception error)
            {
                failure = ExceptionDispatchInfo.Capture(error);
            }
        })
        {
            IsBackground = true,
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(LongestSeconds)), $"Stuck after {lastWait}. {BusyWatch.Report()}");
        failure?.Throw();
    }

    /// <summary>Lets windows paint and background results arrive until the condition holds.</summary>
    public static void WaitUntil(Func<bool> condition, int seconds = 30,
        [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        lastWait = $"{Path.GetFileName(file)}:{line}";
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < until, $"Still waiting after {seconds} s.");
            Pump();
        }
    }

    /// <summary>Lets everything already queued happen.</summary>
    public static void Settle()
    {
        for (var i = 0; i < 10; i++)
            Pump();
    }

    private static void Prepare()
    {
        Application.EnableVisualStyles();
        Application.AddMessageFilter(new FloodGuard());
        Application.ThreadException += (_, e) => crash ??= e.Exception;
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        ProductLanguage.Apply();
        Ui.Answer = question => throw new InvalidOperationException($"Nobody is there to answer: {question}");
    }

    private static void Pump()
    {
        messages = 0;
        BusyWatch.Clear();
        Application.DoEvents();
        ThrowCrash();
        Thread.Sleep(5);
    }

    /// <summary>Names the control that keeps sending itself messages, which would hold a real window up too.</summary>
    private sealed class FloodGuard : IMessageFilter
    {
        private const int Most = 20_000;

        public bool PreFilterMessage(ref Message message)
        {
            if (++messages > Most)
            {
                var control = Control.FromHandle(message.HWnd);
                throw new InvalidOperationException(
                    $"Flooded with message 0x{message.Msg:X} to {control?.GetType().Name} \"{control?.Text}\"");
            }
            return false;
        }
    }

    private static void ThrowCrash()
    {
        if (crash is { } error)
            ExceptionDispatchInfo.Throw(error);
    }
}
