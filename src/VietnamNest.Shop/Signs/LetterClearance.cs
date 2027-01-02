using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs;

/// <summary>Two letters that stand too close, and how far they still have to move apart.</summary>
/// <param name="First">The one on the left or on the line above, as an index into the sign's letters.</param>
/// <param name="MoveMm">Added to the space between letters, or between lines when the two are on different lines.
/// </param>
internal sealed record TouchingLetters(int First, int Second, bool AreOnOneLine, double MoveMm);

/// <summary>
/// Finds letters that run into each other. A font may draw them so, and accents reach into the line above, but
/// letters with sides of their own cannot stand in the same place.
/// </summary>
internal static class LetterClearance
{
    /// <summary>Closer than this counts as touching: two sides would rub where they stand.</summary>
    public const double LeastMm = 1;

    public static IReadOnlyList<TouchingLetters> FindTouching(IReadOnlyList<SignGlyph> glyphs,
        double leastMm = LeastMm)
    {
        var grown = glyphs.Select(glyph => new Lazy<Region>(() => glyph.Shape.Offset(leastMm))).ToList();
        var found = new List<TouchingLetters>();
        for (var i = 0; i < glyphs.Count; i++)
        {
            for (var j = i + 1; j < glyphs.Count; j++)
            {
                if (AreFarApart(glyphs[i].Shape, glyphs[j].Shape, leastMm)
                    || grown[i].Value.Intersect(glyphs[j].Shape).IsEmpty)
                    continue;
                var between = glyphs[i].Line == glyphs[j].Line ? j - i : glyphs[j].Line - glyphs[i].Line;
                var isOneLine = glyphs[i].Line == glyphs[j].Line;
                found.Add(new TouchingLetters(i, j, isOneLine,
                    MoveApart(grown[i].Value, glyphs[j].Shape, isOneLine) / between));
            }
        }
        return found;
    }

    private static bool AreFarApart(Region a, Region b, double least) => a.MaxX + least < b.MinX
        || b.MaxX + least < a.MinX || a.MaxY + least < b.MinY || b.MaxY + least < a.MinY;

    // The second letter moves to the right, or down with its line.
    private static double MoveApart(Region first, Region second, bool isOneLine)
    {
        var (touching, clear) = (0.0, isOneLine ? first.MaxX - second.MinX : second.MaxY - first.MinY);
        while (clear - touching > 0.1)
        {
            var middle = (touching + clear) / 2;
            var moved = isOneLine ? second.Move(middle, 0) : second.Move(0, -middle);
            if (first.Intersect(moved).IsEmpty)
                clear = middle;
            else
                touching = middle;
        }
        return clear;
    }
}
