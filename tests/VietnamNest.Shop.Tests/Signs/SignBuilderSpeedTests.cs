using System.Diagnostics;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Tests.Signs;

/// <summary>Runs after every other test, so nothing else shares the processor.</summary>
[CollectionDefinition("Speed", DisableParallelization = true)]
[Collection(TimedTests.Name)]
public class SpeedCollection;

[Collection("Speed")]
public class SignBuilderSpeedTests
{
    [Theory]
    [InlineData(400, 2)]
    [InlineData(300, 2)]
    [InlineData(2000, 10)]
    public void Build_IsFastEnoughToFollowTyping(double height, double seconds)
    {
        // Twenty letters that differ a little, so none can reuse another's layout.
        var drawings = SignSamples.Letters.ToList();
        var letters = Enumerable.Range(0, 20)
            .Select(i => (Letter: drawings[i % drawings.Count], Height: height * (1 - 0.01 * i)))
            .Select(drawn => (drawn.Letter.Name, drawn.Letter.Draw(drawn.Height)))
            .ToArray();
        var artwork = SignSamples.Row(height, letters);
        var clock = Stopwatch.StartNew();
        var build = SignBuilder.Build(SignSamples.Spec("mica-sang-formex"), artwork, SignSamples.Prices);
        Assert.True(clock.Elapsed.TotalSeconds < seconds, $"took {clock.Elapsed.TotalSeconds:0.0} s");
        Assert.Equal(20, build.Letters.Count);
    }
}
