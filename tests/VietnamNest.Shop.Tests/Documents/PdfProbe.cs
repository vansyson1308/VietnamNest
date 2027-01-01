using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;

namespace VietnamNest.Shop.Tests.Documents;

/// <summary>A piece of text with the start of its baseline, in millimeters from the page's top left corner.</summary>
internal sealed record ProbedText(string Text, double X, double Y);

/// <summary>One subpath of a stroked or filled path, in the same millimeters. Curves keep their end points.</summary>
internal sealed record ProbedPath(IReadOnlyList<(double X, double Y)> Points, bool Stroked, bool Filled);

/// <summary>
/// Reads back what a printed page holds: every letter and every line, through all the transforms, without
/// any of the code that drew it.
/// </summary>
internal sealed partial class PdfProbe
{
    private const double MmPerPoint = 25.4 / 72;

    private readonly Dictionary<string, Dictionary<int, string>> fonts;
    private readonly List<object> operands = [];
    private readonly Stack<double[]> saved = new();
    private readonly List<List<(double X, double Y)>> path = [];
    private double[] matrix = [1, 0, 0, 1, 0, 0];
    private double[] line = [1, 0, 0, 1, 0, 0];
    private Dictionary<int, string> font = [];

    private PdfProbe(PdfPage page)
    {
        WidthMm = page.MediaBox.Width * MmPerPoint;
        HeightMm = page.MediaBox.Height * MmPerPoint;
        fonts = ReadFonts(page);
        Read(Encoding.Latin1.GetString(page.Contents.CreateSingleContent().Stream.UnfilteredValue));
    }

    public double WidthMm { get; }
    public double HeightMm { get; }
    public List<ProbedText> Texts { get; } = [];
    public List<ProbedPath> Paths { get; } = [];

    /// <summary>Letters that would print as an empty box.</summary>
    public int MissingGlyphs { get; private set; }

    /// <summary>Everything written on the page, a line for each piece of text.</summary>
    public string AllText => string.Join('\n', Texts.Select(text => text.Text));

    public static IReadOnlyList<PdfProbe> Open(string file)
    {
        using var pdf = PdfReader.Open(file, PdfDocumentOpenMode.Import);
        return Enumerable.Range(0, pdf.PageCount).Select(i => new PdfProbe(pdf.Pages[i])).ToList();
    }

    /// <summary>The fonts as they are stored in the file, cut down to the letters it uses.</summary>
    public static IReadOnlyList<byte[]> EmbeddedFonts(string file)
    {
        using var pdf = PdfReader.Open(file, PdfDocumentOpenMode.Import);
        return pdf.Pages.Cast<PdfPage>()
            .SelectMany(page => page.Resources.Elements.GetDictionary("/Font") is { } list
                ? list.Elements.Keys.Select(name => list.Elements.GetDictionary(name)!)
                : [])
            .Select(font => ((PdfReference)font.Elements.GetArray("/DescendantFonts")!.Elements[0]).Value)
            .Select(font => ((PdfDictionary)font).Elements.GetDictionary("/FontDescriptor")!)
            .Select(descriptor => descriptor.Elements.GetDictionary("/FontFile2")!)
            .Distinct().Select(program => program.Stream.UnfilteredValue).ToList();
    }

    [GeneratedRegex(@"\((?:\\.|[^\\()])*\)|<[0-9A-Fa-f\s]*>|\[|\]|<<|>>|/[^\s/<>\[\]()]+|[^\s/<>\[\]()]+",
        RegexOptions.Singleline)]
    private static partial Regex Token();

    [GeneratedRegex(@"<([0-9A-Fa-f]{4})>\s*<([0-9A-Fa-f]{4})>\s*<([0-9A-Fa-f]{4,8})>")]
    private static partial Regex Range();

    private static Dictionary<string, Dictionary<int, string>> ReadFonts(PdfPage page)
    {
        var result = new Dictionary<string, Dictionary<int, string>>();
        if (page.Resources.Elements.GetDictionary("/Font") is not { } list)
            return result;
        foreach (var name in list.Elements.Keys)
        {
            var unicode = list.Elements.GetDictionary(name)!.Elements.GetDictionary("/ToUnicode")!;
            var map = Encoding.Latin1.GetString(unicode.Stream.UnfilteredValue);
            var letters = new Dictionary<int, string>();
            foreach (Match match in Range().Matches(map))
            {
                var (from, to) = (Hex(match.Groups[1].Value), Hex(match.Groups[2].Value));
                var first = Encoding.BigEndianUnicode.GetString(Convert.FromHexString(match.Groups[3].Value));
                for (var glyph = from; glyph <= to; glyph++)
                    letters[glyph] = first[..^1] + (char)(first[^1] + glyph - from);
            }
            result[name] = letters;
        }
        return result;
    }

    private static int Hex(string digits) => int.Parse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private void Read(string content)
    {
        foreach (Match match in Token().Matches(content))
        {
            var token = match.Value;
            if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                operands.Add(number);
            else if (token[0] is '/' or '<' or '[' or ']' or '(')
                operands.Add(token);
            else
            {
                Run(token);
                operands.Clear();
            }
        }
    }

    private void Run(string name)
    {
        switch (name)
        {
            case "q": saved.Push(matrix); break;
            case "Q": matrix = saved.Pop(); break;
            case "cm": matrix = Multiply(Numbers(), matrix); break;
            case "BT": line = [1, 0, 0, 1, 0, 0]; break;
            case "Tf": font = fonts[(string)operands[0]]; break;
            case "Tm": line = Numbers(); break;
            case "Td": line = Multiply([1, 0, 0, 1, .. Numbers()], line); break;
            case "Tj" or "TJ": Write(); break;
            case "m": path.Add([At(0)]); break;
            case "l": path[^1].Add(At(0)); break;
            case "c": path[^1].Add(At(4)); break;
            case "h": path[^1].Add(path[^1][0]); break;
            case "re": AddRectangle(); break;
            case "n": path.Clear(); break;
            case "S" or "s": Paint(true, false); break;
            case "f" or "F" or "f*": Paint(false, true); break;
            case "B" or "B*" or "b" or "b*": Paint(true, true); break;
            default: break;
        }
    }

    private double[] Numbers() => operands.OfType<double>().ToArray();

    private void Paint(bool stroked, bool filled)
    {
        Paths.AddRange(path.Select(points => new ProbedPath([.. points], stroked, filled)));
        path.Clear();
    }

    private void AddRectangle()
    {
        var n = Numbers();
        path.Add([OnPage(n[0], n[1]), OnPage(n[0] + n[2], n[1]), OnPage(n[0] + n[2], n[1] + n[3]),
            OnPage(n[0], n[1] + n[3]), OnPage(n[0], n[1])]);
    }

    private void Write()
    {
        var text = new StringBuilder();
        foreach (var codes in operands.OfType<string>().Where(operand => operand[0] == '<'))
        {
            var digits = string.Concat(codes.Trim('<', '>').Where(char.IsAsciiHexDigit));
            for (var i = 0; i + 4 <= digits.Length; i += 4)
            {
                var glyph = Hex(digits.Substring(i, 4));
                if (glyph == 0 || !font.TryGetValue(glyph, out var letter))
                    MissingGlyphs++;
                else
                    text.Append(letter);
            }
        }
        var (x, y) = OnPage(line[4], line[5]);
        Texts.Add(new ProbedText(text.ToString(), x, y));
    }

    private (double X, double Y) At(int index)
    {
        var n = Numbers();
        return OnPage(n[index], n[index + 1]);
    }

    private (double X, double Y) OnPage(double x, double y) => (
        (x * matrix[0] + y * matrix[2] + matrix[4]) * MmPerPoint,
        HeightMm - (x * matrix[1] + y * matrix[3] + matrix[5]) * MmPerPoint);

    private static double[] Multiply(double[] a, double[] b) =>
    [
        a[0] * b[0] + a[1] * b[2], a[0] * b[1] + a[1] * b[3],
        a[2] * b[0] + a[3] * b[2], a[2] * b[1] + a[3] * b[3],
        a[4] * b[0] + a[5] * b[2] + b[4], a[4] * b[1] + a[5] * b[3] + b[5],
    ];
}
