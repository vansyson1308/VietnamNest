using System.Text;
using Clipper2Lib;

namespace VietnamNest.Shop.Fonts;

/// <summary>One typed letter drawn with the glyphs a font has for it, in font units from the pen on the baseline.</summary>
internal sealed record ComposedLetter(GlyphOutline Outline, double Advance, int FirstGlyph, int LastGlyph);

/// <summary>
/// Finds how a font can draw a typed letter: one glyph, a letter with combining marks put on it, or the
/// one-byte characters of the old VNI and TCVN3 fonts.
/// </summary>
internal static class LetterComposer
{
    private const char Horn = '\u031B';
    private const char DotBelow = '\u0323';
    private const char DotlessI = '\u0131';
    private const char DotlessJ = '\u0237';

    // Marks that belong to the letter itself (â, ă, ơ) go on before the tone.
    private const string LetterMarks = "\u0302\u0306\u031B";

    // Gap between a letter and a mark the font gives no place for, in capital heights.
    private const double MarkGap = 0.08;

    private const int FirstTcvn3Byte = 0xA1;
    private const int FirstVniByte = 0xC0;

    /// <summary>A base glyph with the marks still to be put on it.</summary>
    private sealed record Recipe(int Base, IReadOnlyList<(char Mark, int Glyph)> Marks);

    public static VietnameseSupport SupportOf(CharacterMap map, string family)
    {
        if (VietnameseLetters.All.All(letter => FindRecipe(map.Find, letter.ToString()) is not null))
            return VietnameseSupport.FullUnicode;
        if (family.StartsWith("VNI", StringComparison.OrdinalIgnoreCase)
            && VietnameseLetters.All.All(letter => VietnameseLetters.ToVni(letter)!.All(c => map.Find(c) != 0)))
            return VietnameseSupport.Vni;
        if (family.StartsWith(".Vn", StringComparison.OrdinalIgnoreCase)
            && VietnameseLetters.Lower.All(c => FindTcvn3(map.Find, VietnameseLetters.ToTcvn3(c)!.Value) != 0))
            return VietnameseSupport.Tcvn3;
        return VietnameseSupport.None;
    }

    /// <summary>Null when the font has no way to draw the letter.</summary>
    public static ComposedLetter? Compose(FontFile font, string letter)
    {
        var composed = font.Vietnamese switch
        {
            VietnameseSupport.Vni => ComposeVni(font, letter),
            VietnameseSupport.Tcvn3 => ComposeTcvn3(font, letter),
            _ => ComposeUnicode(font, letter),
        };
        return composed is { Outline.IsEmpty: true } ? null : composed;
    }

    private static ComposedLetter? ComposeVni(FontFile font, string letter)
    {
        if (letter.Length == 1 && VietnameseLetters.ToVni(letter[0]) is { } codes)
            return Row(font, codes.Select(code => font.GlyphIndex(code)).ToList());
        return IsTaken(letter, FirstVniByte) ? null : ComposeUnicode(font, letter);
    }

    private static ComposedLetter? ComposeTcvn3(FontFile font, string letter)
    {
        // An "…H" font draws capitals at the small letters' bytes.
        var drawsCapitals = font.Family.EndsWith("H", StringComparison.Ordinal);
        var wanted = drawsCapitals ? letter.ToLowerInvariant() : letter;
        if (wanted.Length == 1 && VietnameseLetters.ToTcvn3(wanted[0]) is { } code)
            return Row(font, [FindTcvn3(font.GlyphIndex, code)]);
        return IsTaken(letter, FirstTcvn3Byte) ? null : ComposeUnicode(font, letter);
    }

    /// <summary>Old fonts keep Vietnamese letters where these characters would be.</summary>
    private static bool IsTaken(string letter, int firstByte) => letter[0] >= firstByte && letter[0] <= 0xFF;

    private static int FindTcvn3(Func<int, int> find, char code)
    {
        var glyph = find(code);
        if (glyph != 0)
            return glyph;
        // Two bytes that font tools often file under a look-alike character.
        return code switch
        {
            '\u00B5' => find(0x03BC),
            '\u00B7' => find(0x2219),
            _ => 0,
        };
    }

    private static ComposedLetter? Row(FontFile font, IReadOnlyList<int> glyphs)
    {
        if (glyphs.Contains(0))
            return null;
        var outline = GlyphOutline.Empty;
        var advance = 0.0;
        foreach (var glyph in glyphs)
        {
            outline = outline.Add(font.Outline(glyph).Place(1, advance, 0));
            advance += font.Advance(glyph);
        }
        return new ComposedLetter(outline, advance, glyphs[0], glyphs[^1]);
    }

    private static ComposedLetter? ComposeUnicode(FontFile font, string letter)
    {
        if (FindRecipe(font.GlyphIndex, letter) is not { } recipe)
            return null;
        var outline = font.Outline(recipe.Base);
        var lastAbove = default((int Glyph, PointD Place)?);
        foreach (var (mark, glyph) in recipe.Marks)
        {
            var drawing = font.Outline(glyph);
            var place = PlaceMark(font, recipe.Base, lastAbove, mark, glyph) ?? StackMark(font, outline, drawing, mark);
            if (place is not { } at || drawing.IsEmpty)
                return null;
            outline = outline.Add(drawing.Place(1, at.x, at.y));
            if (mark is not (Horn or DotBelow))
                lastAbove = (glyph, at);
        }
        return new ComposedLetter(outline, font.Advance(recipe.Base), recipe.Base, recipe.Base);
    }

    private static Recipe? FindRecipe(Func<int, int> find, string letter)
    {
        var whole = letter.Normalize(NormalizationForm.FormC);
        if (Rune.TryGetRuneAt(whole, 0, out var only) && only.Utf16SequenceLength == whole.Length
            && find(only.Value) is > 0 and var glyph)
            return new Recipe(glyph, []);

        var parts = letter.Normalize(NormalizationForm.FormD);
        if (!Rune.TryGetRuneAt(parts, 0, out var start) || start.Utf16SequenceLength == parts.Length)
            return null;
        var marks = parts[start.Utf16SequenceLength..].OrderBy(mark => LetterMarks.Contains(mark) ? 0 : 1).ToList();
        for (var kept = marks.Count - 1; kept >= 0; kept--)
        {
            var loose = marks.Skip(kept).Select(mark => (Mark: mark, Glyph: find(mark))).ToList();
            var root = FindRoot(find, start + string.Concat(marks.Take(kept)), loose.Any(m => IsAbove(m.Mark)));
            if (root != 0 && loose.All(m => m.Glyph != 0))
                return new Recipe(root, loose);
        }
        return null;
    }

    private static int FindRoot(Func<int, int> find, string root, bool hasMarkAbove)
    {
        root = root.Normalize(NormalizationForm.FormC);
        if (hasMarkAbove && root is "i" or "j")
            return find(root == "i" ? DotlessI : DotlessJ);
        return root.Length == 1 ? find(root[0]) : 0;
    }

    private static bool IsAbove(char mark) => mark is not (Horn or DotBelow);

    private static PointD? PlaceMark(FontFile font, int letter, (int Glyph, PointD Place)? lastAbove, char mark,
        int glyph)
    {
        if (!IsAbove(mark) || lastAbove is not { } lower)
            return font.MarkPlace(letter, glyph, false);
        return font.MarkPlace(lower.Glyph, glyph, true) is { } place
            ? new PointD(lower.Place.x + place.x, lower.Place.y + place.y)
            : null;
    }

    /// <summary>
    /// Centers a mark over or under what is drawn so far. A horn has to touch its letter, so it is not guessed.
    /// </summary>
    private static PointD? StackMark(FontFile font, GlyphOutline letter, GlyphOutline mark, char kind)
    {
        if (kind == Horn || letter.IsEmpty || mark.IsEmpty)
            return null;
        var tolerance = font.UnitsPerEm / 1000.0;
        var under = Clipper.GetBounds(letter.Flatten(tolerance));
        var over = Clipper.GetBounds(mark.Flatten(tolerance));
        var gap = MarkGap * font.CapHeight;
        var x = (under.left + under.right - over.left - over.right) / 2;
        return kind == DotBelow
            ? new PointD(x, Math.Min(0, under.top) - gap - over.bottom)
            : new PointD(x, under.bottom + gap - over.top);
    }
}
