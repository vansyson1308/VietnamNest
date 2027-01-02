using System.Diagnostics;
using VietnamNest.Shop.Fonts;

namespace VietnamNest.Shop.Tests.Fonts;

[Collection(TimedTests.Name)]
public sealed class InstalledFontsSpeedTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("shop-fonts").FullName;

    public void Dispose() => Directory.Delete(folder, true);

    [Fact]
    public void List_ReadsThreeHundredFontsInUnderTwoSeconds()
    {
        for (var i = 0; i < 150; i++)
        {
            File.Copy(TestFonts.Regular, Path.Combine(folder, $"r{i}.ttf"));
            File.Copy(TestFonts.Bold, Path.Combine(folder, $"b{i}.ttf"));
        }
        var installed = new InstalledFonts(folder, []);
        var watch = Stopwatch.StartNew();
        Assert.Equal(300, installed.List().Count);
        var first = watch.Elapsed;
        watch.Restart();
        Assert.Equal(300, installed.List().Count);
        Assert.True(first < TimeSpan.FromSeconds(2), $"First list: {first}");
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(0.5), $"Second list: {watch.Elapsed}");
    }
}
