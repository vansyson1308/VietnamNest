using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace VietnamNest.Shop.Importing;

/// <summary>
/// Mends two things in a text DXF that the CAD library stumbles over. Files older than 2007 keep text in the
/// Windows code page of whoever drew them: letters outside plain ASCII are rewritten the way DXF itself
/// allows, as \U+XXXX. Simple programs, and R12, leave out the list of layers or the handles in it, and the
/// library then puts those lines on layer 0: both are filled in.
/// </summary>
internal static class DxfText
{
    private const int HeaderBytes = 65536;
    private const int VietnameseWindows = 1258;

    private static readonly TimeSpan RegexTime = TimeSpan.FromSeconds(1);

    private static readonly Regex CodePage = new(@"\$DWGCODEPAGE\s+3\s+[A-Za-z_]*(\d{3,5})",
        RegexOptions.CultureInvariant, RegexTime);

    private static readonly Regex Version = new(@"\$ACADVER\s+1\s+AC(\d{4})", RegexOptions.CultureInvariant, RegexTime);

    private static readonly Regex Escaped = new(@"\\U\+([0-9A-Fa-f]{4})", RegexOptions.CultureInvariant, RegexTime);

    /// <summary>The mended file, or the file itself when it needs nothing.</summary>
    /// <param name="objects">How many of each object the file holds, by DXF name, blocks included.</param>
    public static Stream Mend(Stream file, out IReadOnlyDictionary<string, int> objects)
    {
        objects = new Dictionary<string, int>();
        var bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        file.Position = 0;
        var header = Encoding.Latin1.GetString(bytes, 0, Math.Min(bytes.Length, HeaderBytes));
        if (header.StartsWith("AutoCAD Binary"))
            return file;

        var version = Version.Match(header);
        var isUnicode = version.Success && int.Parse(version.Groups[1].Value, CultureInfo.InvariantCulture) >= 1021;
        var needsEscapes = !isUnicode && !Ascii.IsValid(bytes);
        var decoded = Decode(bytes, header);
        var text = decoded.TrimStart('\uFEFF');
        var scan = new LayerScan(text);
        objects = scan.Objects;
        var mended = WithAllLayers(text, scan);
        if (!needsEscapes)
            return ReferenceEquals(mended, decoded) ? file : new MemoryStream(Encoding.UTF8.GetBytes(mended));
        return new MemoryStream(Encoding.ASCII.GetBytes(Escape(mended.Normalize(NormalizationForm.FormC))));
    }

    public static string Unescape(string text) => text.Contains("\\U+")
        ? Escaped.Replace(text, match => ((char)Convert.ToInt32(match.Groups[1].Value, 16)).ToString())
        : text;

    private static string Escape(string text)
    {
        var escaped = new StringBuilder(text.Length + text.Length / 8);
        foreach (var letter in text)
        {
            if (letter < 128)
                escaped.Append(letter);
            else
                escaped.Append("\\U+").Append(((int)letter).ToString("X4", CultureInfo.InvariantCulture));
        }
        return escaped.ToString();
    }

    // Many programs write UTF-8 whatever their header says, and text in a code page is hardly ever valid UTF-8.
    private static string Decode(byte[] bytes, string header)
    {
        if (bytes is [0xFF, 0xFE, ..])
            return Encoding.Unicode.GetString(bytes);
        try
        {
            return new UTF8Encoding(false, true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            var page = CodePage.Match(header);
            var number = page.Success
                ? int.Parse(page.Groups[1].Value, CultureInfo.InvariantCulture)
                : VietnameseWindows;
            return Named(number).GetString(bytes);
        }
    }

    private static Encoding Named(int codePage)
    {
        try
        {
            return Encoding.GetEncoding(codePage);
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException)
        {
            return Encoding.Latin1;
        }
    }

    private static string WithAllLayers(string text, LayerScan layers)
    {
        var additions = layers.Additions().OrderBy(addition => addition.At).ToList();
        if (additions.Count == 0)
            return text;

        var mended = new StringBuilder(text.Length + additions.Sum(addition => addition.Text.Length));
        var copied = 0;
        foreach (var (at, added) in additions)
        {
            mended.Append(text, copied, at - copied).Append(added);
            copied = at;
        }
        return mended.Append(text, copied, text.Length - copied).ToString();
    }

    /// <summary>Notes the layers listed, the layers used, where the list is, and what is drawn.</summary>
    private sealed class LayerScan
    {
        // Far above the handles CAD programs give out.
        private const uint FirstHandle = 0xF0000000;

        private readonly HashSet<string> listed = new(StringComparer.OrdinalIgnoreCase) { "0" };
        private readonly HashSet<string> used = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<int> withoutHandle = [];
        private readonly Dictionary<string, int> objects = [];
        private int listEnd = -1;
        private int tablesStart = -1;
        private int drawingStart = -1;

        public LayerScan(string text)
        {
            var (section, table, kind, kindAt, at) = ("", "", "", 0, 0);
            var entryAt = -1;
            while (at < text.Length)
            {
                var pairAt = at;
                var code = Line(text, ref at);
                var value = Line(text, ref at);
                if (code is "0")
                {
                    // An entry that came to its end without naming its handle.
                    if (entryAt >= 0)
                        withoutHandle.Add(entryAt);
                    (kind, kindAt) = (value.ToString(), pairAt);
                    if (section is "BLOCKS" or "ENTITIES")
                        objects[kind] = objects.GetValueOrDefault(kind) + 1;
                    entryAt = kind == "LAYER" && table == "LAYER" ? at : -1;
                    if (kind == "ENDTAB" && table == "LAYER")
                        listEnd = pairAt;
                    if (kind == "ENDTAB")
                        table = "";
                }
                else if (code is "5")
                {
                    entryAt = -1;
                }
                else if (code is "2" && kind == "SECTION")
                {
                    (section, kind) = (value.ToString(), "");
                    if (section == "TABLES")
                        tablesStart = at;
                    if (section is "BLOCKS" or "ENTITIES" && drawingStart < 0)
                        drawingStart = kindAt;
                }
                else if (code is "2" && kind == "TABLE")
                {
                    (table, kind) = (value.ToString(), "");
                }
                else if (code is "2" && kind == "LAYER" && table == "LAYER")
                {
                    listed.Add(value.ToString());
                }
                else if (code is "8" && section is "BLOCKS" or "ENTITIES")
                {
                    used.Add(value.ToString());
                }
            }
        }

        public IReadOnlyDictionary<string, int> Objects => objects;

        /// <summary>What to put in, and where. Without a handle the library passes a layer over.</summary>
        public IEnumerable<(int At, string Text)> Additions()
        {
            var handle = FirstHandle;
            foreach (var at in withoutHandle)
                yield return (at, $"5\n{handle++:X}\n");

            var missing = used.Except(listed, StringComparer.OrdinalIgnoreCase).Where(name => name.Length > 0).ToList();
            if (missing.Count == 0)
                yield break;
            var list = string.Concat(missing.Select(name =>
                $"0\nLAYER\n5\n{handle++:X}\n100\nAcDbSymbolTableRecord\n100\nAcDbLayerTableRecord\n"
                + $"2\n{name}\n70\n0\n62\n7\n6\nContinuous\n"));
            var table = $"0\nTABLE\n2\nLAYER\n70\n{missing.Count}\n{list}0\nENDTAB\n";
            if (listEnd >= 0)
                yield return (listEnd, list);
            else if (tablesStart >= 0)
                yield return (tablesStart, table);
            else if (drawingStart >= 0)
                yield return (drawingStart, $"0\nSECTION\n2\nTABLES\n{table}0\nENDSEC\n");
        }

        private static ReadOnlySpan<char> Line(string text, ref int at)
        {
            var end = text.IndexOf('\n', at);
            var line = text.AsSpan(at, (end < 0 ? text.Length : end) - at).Trim();
            at = end < 0 ? text.Length : end + 1;
            return line;
        }
    }
}
