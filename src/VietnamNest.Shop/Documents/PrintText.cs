using System.Globalization;
using System.Text;
using OpenNest.Reporting;
using VietnamNest.Shop.Fonts;

namespace VietnamNest.Shop.Documents;

/// <summary>Measures and breaks text set in the font the documents carry with them.</summary>
internal static class PrintText
{
    /// <summary>The font is wide, so it is printed a little narrower.</summary>
    public const double Narrowing = 0.9;

    private const string Ellipsis = "…";

    private static readonly Lazy<FontFile> Regular = new(() => Load("DejaVuSans"));
    private static readonly Lazy<FontFile> Heavy = new(() => Load("DejaVuSans-Bold"));

    /// <summary>The width of one line, in millimeters.</summary>
    public static double Width(string text, TextStyle style)
    {
        var font = style.Bold ? Heavy.Value : Regular.Value;
        var units = text.EnumerateRunes().Sum(rune => font.Advance(font.GlyphIndex(rune.Value)));
        return units / font.UnitsPerEm * style.Points * Narrowing * PrintPage.MmPerPoint;
    }

    /// <summary>
    /// Text every letter of which can be printed: accents typed apart are joined, signs the font lacks are
    /// left out, and a letter it lacks becomes a question mark so that nobody misses it.
    /// </summary>
    public static string Clean(string? text)
    {
        var result = new StringBuilder();
        foreach (var rune in Compose(text ?? "").EnumerateRunes())
        {
            if (rune.Value is '\n' || IsPrintable(rune))
                result.Append(rune.ToString());
            else if (Rune.IsWhiteSpace(rune))
                result.Append(rune.Value == '\r' ? "" : " ");
            else if (Rune.IsLetterOrDigit(rune))
                result.Append('?');
        }
        return result.ToString().Trim();
    }

    /// <summary>Breaks text between words, and inside a word only when it is wider than the whole line.</summary>
    public static IReadOnlyList<string> Wrap(string? text, TextStyle style, double width)
    {
        var lines = new List<string>();
        foreach (var paragraph in Clean(text).Split('\n'))
            WrapParagraph(paragraph, style, width, lines);
        return lines;
    }

    /// <summary>One line cut off with an ellipsis when it is too long.</summary>
    public static string Fit(string? text, TextStyle style, double width)
    {
        var line = Clean(text).Replace('\n', ' ');
        if (Width(line, style) <= width)
            return line;
        while (line.Length > 1 && Width(line + Ellipsis, style) > width)
            line = WithoutLast(line).TrimEnd();
        return line + Ellipsis;
    }

    private static void WrapParagraph(string paragraph, TextStyle style, double width, List<string> lines)
    {
        var line = "";
        foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var longer = line.Length == 0 ? word : $"{line} {word}";
            if (Width(longer, style) <= width)
            {
                line = longer;
                continue;
            }
            if (line.Length > 0)
                lines.Add(line);
            line = BreakWord(word, style, width, lines);
        }
        lines.Add(line);
    }

    /// <summary>Adds full lines of a word that is too wide and returns what is left of it.</summary>
    private static string BreakWord(string word, TextStyle style, double width, List<string> lines)
    {
        while (Width(word, style) > width && word.Length > 1)
        {
            var head = word;
            while (head.Length > 1 && Width(head, style) > width)
                head = WithoutLast(head);
            if (head.Length == word.Length)
                break;
            lines.Add(head);
            word = word[head.Length..];
        }
        return word;
    }

    private static string WithoutLast(string text) =>
        text[..^(text.Length > 1 && char.IsSurrogatePair(text[^2], text[^1]) ? 2 : 1)];

    private static string Compose(string text)
    {
        try
        {
            return text.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            // Half of a surrogate pair, as a cut-off message leaves behind.
            return string.Concat(text.EnumerateRunes());
        }
    }

    // PDFsharp writes wrong codes for what lies beyond the first plane, such as emoji. Invisible marks that
    // chat apps add would only split words.
    private static bool IsPrintable(Rune rune) => rune.IsBmp && !Rune.IsControl(rune)
        && Rune.GetUnicodeCategory(rune) != UnicodeCategory.Format
        && Regular.Value.GlyphIndex(rune.Value) > 0 && Heavy.Value.GlyphIndex(rune.Value) > 0;

    private static FontFile Load(string name)
    {
        var resource = $"OpenNest.Reporting.Fonts.{name}.ttf";
        using var source = typeof(ReportFonts).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Bundled font missing: {name}.");
        using var copy = new MemoryStream();
        source.CopyTo(copy);
        copy.Position = 0;
        return FontFile.Read(copy);
    }
}
