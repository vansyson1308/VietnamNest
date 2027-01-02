namespace VietnamNest.Shop.Signs;

/// <summary>
/// The space between letters and between lines at which no letter touches another. Moving one pair apart can
/// push the next together, so the sign is drawn again with the numbers before they are given to the shop, which
/// types one number for all lines.
/// </summary>
internal sealed class LetterSpread
{
    private const int MostAttempts = 20;

    private readonly Func<IReadOnlyList<SignLine>, SignArtwork>? redraw;

    public LetterSpread(IReadOnlyList<SignLine> lines, SignArtwork artwork,
        Func<IReadOnlyList<SignLine>, SignArtwork>? redraw)
    {
        this.redraw = redraw;
        var touching = LetterClearance.FindTouching(artwork.Glyphs);
        InLine = touching.Where(pair => pair.AreOnOneLine).ToList();
        AcrossLines = touching.Where(pair => !pair.AreOnOneLine).ToList();
        if (InLine.Count > 0)
        {
            (SpacingMm, lines) = Part(lines, artwork, InLine, line => line.LetterSpacingMm,
                (line, mm) => line with { LetterSpacingMm = mm });
            // Wider lines stand elsewhere, and may run into each other there.
            if (redraw is not null)
            {
                artwork = redraw(lines);
                AcrossLines = AcrossLines.Concat(TouchingIn(artwork, false)).DistinctBy(Pair).ToList();
            }
        }
        if (AcrossLines.Count > 0)
        {
            (GapMm, _) = Part(lines, artwork, AcrossLines, line => line.GapBelowMm,
                (line, mm) => line with { GapBelowMm = mm });
        }
    }

    public IReadOnlyList<TouchingLetters> InLine { get; }
    public IReadOnlyList<TouchingLetters> AcrossLines { get; }

    /// <summary>What to type as the space between letters, when some touch on their line.</summary>
    public double SpacingMm { get; }

    /// <summary>What to type as the space below a line, when some touch across lines.</summary>
    public double GapMm { get; }

    private static (int, int) Pair(TouchingLetters pair) => (pair.First, pair.Second);

    private static List<TouchingLetters> TouchingIn(SignArtwork artwork, bool onOneLine) =>
        LetterClearance.FindTouching(artwork.Glyphs).Where(pair => pair.AreOnOneLine == onOneLine).ToList();

    private (double Mm, IReadOnlyList<SignLine> Lines) Part(IReadOnlyList<SignLine> lines, SignArtwork artwork,
        IReadOnlyList<TouchingLetters> touching, Func<SignLine, double> spaceOf,
        Func<SignLine, double, SignLine> withSpace)
    {
        var mm = double.NegativeInfinity;
        for (var attempt = 0; attempt < MostAttempts && touching.Count > 0; attempt++)
        {
            mm = Math.Max(mm + 1, Math.Ceiling(
                touching.Max(pair => spaceOf(lines[artwork.Glyphs[pair.First].Line]) + pair.MoveMm)));
            lines = lines.Select(line => withSpace(line, mm)).ToList();
            if (redraw is null)
                break;
            artwork = redraw(lines);
            touching = TouchingIn(artwork, touching[0].AreOnOneLine);
        }
        return (mm, lines);
    }
}
