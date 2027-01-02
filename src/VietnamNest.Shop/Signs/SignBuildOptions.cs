using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs;

/// <summary>Choices about the drawings that change neither price nor construction.</summary>
public sealed record SignBuildOptions
{
    /// <summary>Engraves the outline of every LED module on the back, not only the cross at its middle.</summary>
    public bool MarkModuleOutlines { get; init; }

    /// <summary>
    /// Letters put in front of every part code, so that two signs cut from one sheet never share a code.
    /// </summary>
    public string CodePrefix { get; init; } = "";

    /// <summary>
    /// Draws a letter of the artwork again at another height, in its own place; null when it cannot. A font's
    /// curves are cut into chords by size, so a letter drawn larger is not quite the small one scaled up.
    /// </summary>
    internal Func<SignGlyph, double, Region?>? LetterAt { get; init; }

    /// <summary>Draws the sign again with other spacing; null when it was not typed.</summary>
    internal Func<IReadOnlyList<SignLine>, SignArtwork>? Redraw { get; init; }
}
