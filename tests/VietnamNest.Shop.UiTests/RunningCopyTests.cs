using OpenNest.Product;

namespace VietnamNest.Shop.UiTests;

public sealed class RunningCopyTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"vietnamnest-copy-{Guid.NewGuid():N}");

    [Fact]
    public void Second_Start_Shows_The_Open_Window_And_Gives_Way() => WindowThread.Run(() =>
    {
        using var window = new Form { ShowInTaskbar = false };
        using var first = RunningCopy.Claim(folder, out _);
        Assert.NotNull(first);
        window.Show();
        first.Show(window);
        window.WindowState = FormWindowState.Minimized;
        var second = Task.Run(() => (Copy: RunningCopy.Claim(folder + @"\", out var isSilent), isSilent));
        WindowThread.WaitUntil(() => second.IsCompleted);
        Assert.Null(second.Result.Copy);
        Assert.False(second.Result.isSilent);
        WindowThread.WaitUntil(() => window.WindowState == FormWindowState.Normal);
    });

    [Fact]
    public void Another_Folder_Opens_Beside_It()
    {
        using var first = RunningCopy.Claim(folder, out _);
        using var other = RunningCopy.Claim(folder + "-2", out _);
        Assert.NotNull(other);
    }

    [Fact]
    public void A_Copy_That_Is_Closing_Is_Waited_For()
    {
        var first = RunningCopy.Claim(folder, out _)!;
        var second = Task.Run(() => RunningCopy.Claim(folder, out _));
        Thread.Sleep(300);
        first.Dispose();
        using var claimed = second.Result;
        Assert.NotNull(claimed);
    }

    [Fact]
    public void A_Copy_That_Does_Not_Answer_Is_Told_Of()
    {
        using var first = RunningCopy.Claim(folder, out _);
        Assert.Null(RunningCopy.Claim(folder, out var isSilent, TimeSpan.FromMilliseconds(100)));
        Assert.True(isSilent);
    }
}
