using System.Globalization;
using System.Text;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Fonts;

/// <summary>Lettering turned into shapes, with what the shop should know about it.</summary>
public sealed record ShapedText(SignArtwork Artwork, IReadOnlyList<Notice> Notices)
{
    /// <summary>
    /// The true curves behind each glyph of <see cref="Artwork"/>, in the same order and sign coordinates.
    /// Strokes that overlap in the font are not merged here.
    /// </summary>
    public IReadOnlyList<GlyphOutline> Curves { get; init; } = [];

    /// <summary>
    /// The font that drew each glyph, in the same order: capitals of an old ".Vn" font come from its
    /// "H" companion.
    /// </summary>
    public IReadOnlyList<FontFile> Fonts { get; init; } = [];
}

/// <summary>Turns typed lines into letters of the asked height. Keeps the fonts it has opened.</summary>
public sealed class TextShaper(InstalledFonts? installedFonts = null)
{
    private const int MostOpenFonts = 32;

    private readonly Dictionary<(string Path, int Face), (DateTime Changed, FontFile Font)> open = new();

    /// <summary>A letter on its line: baseline at zero, X still counted from the line's own start.</summary>
    private sealed record PlacedLetter(string Text, GlyphOutline Curves, Region Shape, FontFile Font);

    private sealed record ShapedLine(int Index, SignLine Line, IReadOnlyList<PlacedLetter> Letters)
    {
        public double MinX => Letters.Min(letter => letter.Shape.MinX);
        public double MaxX => Letters.Max(letter => letter.Shape.MaxX);
        public double MinY => Letters.Min(letter => letter.Shape.MinY);
        public double Width => MaxX - MinX;
    }

    public ShapedText Shape(IReadOnlyList<SignLine> lines)
    {
        var notices = new List<Notice>();
        var shaped = new List<ShapedLine>();
        for (var i = 0; i < lines.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i].Text))
                continue;
            if (ShapeLine(lines[i], i, notices) is { Count: > 0 } letters)
                shaped.Add(new ShapedLine(i, lines[i], letters));
        }
        return Arrange(shaped, notices);
    }

    /// <summary>One letter of a line drawn at another height; null when the font does not have it.</summary>
    internal Region? LetterAt(SignLine line, string letter, double capHeightMm) =>
        ShapeLine(line with { Text = letter, CapHeightMm = capHeightMm }, 0, []) is [var drawn] ? drawn.Shape : null;

    private static ShapedText Arrange(List<ShapedLine> lines, List<Notice> notices)
    {
        if (lines.Count == 0)
            return new ShapedText(new SignArtwork([]), notices);
        var baselines = Baselines(lines);
        var lowest = lines.Zip(baselines, (line, baseline) => line.MinY + baseline).Min();
        var width = lines.Max(line => line.Width);

        var glyphs = new List<SignGlyph>();
        var curves = new List<GlyphOutline>();
        foreach (var (line, baseline) in lines.Zip(baselines))
        {
            var dx = Indent(line.Line.Align, width - line.Width) - line.MinX;
            var dy = baseline - lowest;
            foreach (var letter in line.Letters)
            {
                glyphs.Add(new SignGlyph
                {
                    Text = letter.Text,
                    Line = line.Index,
                    Shape = letter.Shape.Move(dx, dy),
                    HeightMm = line.Line.CapHeightMm,
                });
                curves.Add(letter.Curves.Place(1, dx, dy));
            }
        }
        return new ShapedText(new SignArtwork(glyphs), notices)
        {
            Curves = curves,
            Fonts = lines.SelectMany(line => line.Letters).Select(letter => letter.Font).ToList(),
        };
    }

    private static List<double> Baselines(List<ShapedLine> lines)
    {
        var result = new List<double> { 0 };
        for (var i = 1; i < lines.Count; i++)
            result.Add(result[i - 1] - lines[i - 1].Line.GapBelowMm - lines[i].Line.CapHeightMm);
        return result;
    }

    private static double Indent(TextAlign align, double room) => align switch
    {
        TextAlign.Left => 0,
        TextAlign.Right => room,
        _ => room / 2,
    };

    private List<PlacedLetter> ShapeLine(SignLine line, int index, List<Notice> notices)
    {
        if (!(line.CapHeightMm > 0) || !double.IsFinite(line.CapHeightMm + line.LetterSpacingMm + line.GapBelowMm))
        {
            notices.Add(Problem($"Dòng {index + 1}: chiều cao chữ phải lớn hơn 0 mm."));
            return [];
        }
        if (line.Font is not { } choice)
        {
            notices.Add(Problem($"Dòng {index + 1}: chưa chọn font."));
            return [];
        }
        try
        {
            var writer = new LineWriter(this, Open(choice), line);
            var letters = writer.Write();
            if (writer.Missing.Count > 0)
                notices.Add(MissingLetters(writer, index));
            return letters;
        }
        catch (FontException error)
        {
            var message = char.ToLowerInvariant(error.Message[0]) + error.Message[1..];
            notices.Add(Problem($"Dòng {index + 1}: {message}"));
            return [];
        }
    }

    private static Notice MissingLetters(LineWriter writer, int index)
    {
        var missing = string.Join(", ", writer.Missing);
        var font = writer.Font;
        var advice = font.Vietnamese == VietnameseSupport.Tcvn3 && !font.Family.EndsWith('H')
            ? $"Chữ hoa có dấu nằm trong font {font.Family}H: cài thêm font đó hoặc chọn font Unicode."
            : "Chọn font khác hoặc đổi chữ.";
        return Problem($"Dòng {index + 1}: font {font.Family} không có {missing}. {advice}");
    }

    private static Notice Problem(string text) => new(NoticeLevel.Problem, text);

    private FontFile Open(FontChoice choice)
    {
        var key = (choice.FilePath, choice.FaceIndex);
        var changed = ChangedAt(choice.FilePath);
        lock (open)
        {
            if (open.TryGetValue(key, out var known) && known.Changed == changed)
                return known.Font;
            var font = FontFile.Open(choice.FilePath, choice.FaceIndex);
            if (open.Count >= MostOpenFonts)
                open.Clear();
            open[key] = (changed, font);
            return font;
        }
    }

    private static DateTime ChangedAt(string path)
    {
        try
        {
            return File.GetLastWriteTimeUtc(path);
        }
        catch (Exception error) when (FontFile.IsFileError(error))
        {
            // Opening the file next reports what is wrong with it.
            return default;
        }
    }

    private FontFile? OpenCapitalsOf(FontFile font) =>
        installedFonts?.CapitalsOf(font) is { } capitals ? Open(capitals.ToChoice()) : null;

    /// <summary>Writes one line from left to right.</summary>
    private sealed class LineWriter(TextShaper shaper, FontFile font, SignLine line)
    {
        private const double EmPerMissingSpace = 0.28;
        private const int SpacesPerTab = 4;

        private readonly List<PlacedLetter> letters = [];
        private readonly Dictionary<string, (GlyphOutline Curves, Region Shape)> drawn = new();
        private readonly double scale = line.CapHeightMm / font.CapHeight;
        private double pen;
        private int lastGlyph;
        private FontFile? capitals;
        private bool hasLookedForCapitals;

        public FontFile Font => font;

        /// <summary>Letters no glyph was found for, each once, in the order typed.</summary>
        public List<string> Missing { get; } = [];

        public List<PlacedLetter> Write()
        {
            foreach (var cluster in Clusters(line.Text))
            {
                if (cluster.All(char.IsWhiteSpace))
                    AddSpace(cluster);
                else
                    AddLetter(cluster);
            }
            return letters;
        }

        private void AddSpace(string space)
        {
            var glyph = font.GlyphIndex(' ');
            var width = glyph != 0 ? font.Advance(glyph) : EmPerMissingSpace * font.UnitsPerEm;
            pen += (width * scale + line.LetterSpacingMm) * (space == "\t" ? SpacesPerTab : 1);
            lastGlyph = glyph;
        }

        private void AddLetter(string cluster)
        {
            var source = font;
            var letter = LetterComposer.Compose(font, cluster);
            if (letter is null && NeedsCapitals(cluster) && Capitals() is { } companion)
            {
                source = companion;
                letter = LetterComposer.Compose(companion, cluster);
            }
            if (letter is null)
            {
                if (!Missing.Contains(cluster))
                    Missing.Add(cluster);
                return;
            }
            var sourceScale = ReferenceEquals(source, font) ? scale : line.CapHeightMm / source.CapHeight;
            if (lastGlyph != 0 && ReferenceEquals(source, font))
                pen += font.Kerning(lastGlyph, letter.FirstGlyph) * scale;
            if (!drawn.TryGetValue(cluster, out var drawing))
            {
                var curves = letter.Outline.Place(sourceScale, 0, 0);
                drawn[cluster] = drawing = (curves, curves.ToRegion());
            }
            letters.Add(new PlacedLetter(cluster, drawing.Curves.Place(1, pen, 0), drawing.Shape.Move(pen, 0), source));
            pen += letter.Advance * sourceScale + line.LetterSpacingMm;
            lastGlyph = ReferenceEquals(source, font) ? letter.LastGlyph : 0;
        }

        private bool NeedsCapitals(string cluster) =>
            font.Vietnamese == VietnameseSupport.Tcvn3 && cluster.Length == 1
            && VietnameseLetters.Contains(cluster[0]) && char.IsUpper(cluster[0]);

        private FontFile? Capitals()
        {
            if (!hasLookedForCapitals)
                capitals = shaper.OpenCapitalsOf(font);
            hasLookedForCapitals = true;
            return capitals;
        }

        /// <summary>The text as letters, each with any marks typed after it, in composed form.</summary>
        private static List<string> Clusters(string text)
        {
            var clean = string.Concat(text.EnumerateRunes().Where(rune => !IsInvisible(rune)).Select(ToPlain));
            var result = new List<string>();
            foreach (var rune in clean.Normalize(NormalizationForm.FormC).EnumerateRunes())
            {
                var joins = VietnameseLetters.IsCombiningMark(rune) && result.Count > 0
                    && !result[^1].All(char.IsWhiteSpace);
                if (joins)
                    result[^1] += rune.ToString();
                else
                    result.Add(rune.ToString());
            }
            return result;
        }

        /// <summary>
        /// Letters people copy from a chat in "bold" or wide characters, which are symbols to a font, as the
        /// letters they stand for.
        /// </summary>
        private static string ToPlain(Rune rune) =>
            rune.Value is (>= 0x1D400 and <= 0x1D7FF) or (>= 0xFF01 and <= 0xFF5E)
                ? rune.ToString().Normalize(NormalizationForm.FormKC)
                : rune.ToString();

        // Variation selectors come behind a heart or a star pasted from a phone.
        private static bool IsInvisible(Rune rune) => rune.Value is >= 0xFE00 and <= 0xFE0F
            || Rune.GetUnicodeCategory(rune) is UnicodeCategory.Format
            || (Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control && !Rune.IsWhiteSpace(rune));
    }
}
