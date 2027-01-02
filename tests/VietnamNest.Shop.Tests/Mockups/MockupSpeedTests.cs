using System.Diagnostics;
using VietnamNest.Shop.Mockups;
using Xunit.Abstractions;

namespace VietnamNest.Shop.Tests.Mockups;

[Collection(TimedTests.Name)]
public class MockupSpeedTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Render_Twelve_Megapixels_Takes_Less_Than_Three_Seconds(bool isNight)
    {
        var street = StreetPhoto.Usual(4032, 3024);
        var photo = MockupSamples.Plain(street.Width, street.Height, new Rgb(170, 160, 150));
        var mockup = MockupSamples.On(street) with { IsNight = isNight };
        var build = MockupSamples.Word("mica-sang-nhom", 800);
        var look = MockupSamples.LookOf(build);
        var preview = photo.Shrink(1300);
        MockupRenderer.Render(preview, mockup, build, look);

        var timer = Stopwatch.StartNew();
        Assert.NotNull(MockupRenderer.Render(preview, mockup, build, look));
        output.WriteLine($"preview {preview.Width} x {preview.Height}: {timer.ElapsedMilliseconds} ms");
        timer.Restart();
        Assert.NotNull(MockupRenderer.Render(photo, mockup, build, look));
        output.WriteLine($"12 megapixels: {timer.ElapsedMilliseconds} ms on {Environment.ProcessorCount} cores");
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(3), $"{timer.Elapsed}");
    }
}
