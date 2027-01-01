namespace VietnamNest.Shop.Signs;

/// <summary>Choices about the drawings that change neither price nor construction.</summary>
public sealed record SignBuildOptions
{
    /// <summary>Engraves the outline of every LED module on the back, not only the cross at its middle.</summary>
    public bool MarkModuleOutlines { get; init; }
}
