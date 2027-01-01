namespace VietnamNest.Shop.Tests;

/// <summary>
/// Tests that measure time, or whose layouts get better with it. They run one at a time after all others,
/// so that a busy build machine does not fail them.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TimedTests
{
    public const string Name = "Timed";
}
