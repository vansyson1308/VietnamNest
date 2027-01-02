namespace VietnamNest.Shop.Fonts;

/// <summary>PostScript outlines of an .otf font (CFF version 1), plain or character-keyed.</summary>
internal sealed class CffTable
{
    private const int CharsetOperator = 15;
    private const int CharStringsOperator = 17;
    private const int PrivateOperator = 18;
    private const int SubroutinesOperator = 19;
    private const int FontMatrixOperator = 1207;
    private const int RegistryOperator = 1230;
    private const int FontArrayOperator = 1236;
    private const int FontSelectOperator = 1237;
    private const int LastPredefinedCharset = 2;
    private const int LastIsoAdobeGlyph = 228;

    private readonly FontData table;
    private readonly CffIndex charStrings;
    private readonly CffIndex globalSubroutines;
    private readonly int charset;
    private readonly int? fontSelect;
    private readonly List<FontPart> parts = [];

    /// <summary>What one group of glyphs shares: its subroutines and its map to font units.</summary>
    private sealed record FontPart(CffIndex Subroutines, double[] Matrix);

    public CffTable(FontData table, double unitsPerEm)
    {
        this.table = table;
        var names = CffIndex.Read(table, table.U8(2));
        var tops = CffIndex.Read(table, names.End);
        var strings = CffIndex.Read(table, tops.End);
        globalSubroutines = CffIndex.Read(table, strings.End);
        var top = ReadDictionary(tops[0]);
        charStrings = CffIndex.Read(table, OffsetOf(top, CharStringsOperator) ?? throw FontException.Damaged());
        charset = OffsetOf(top, CharsetOperator) ?? 0;
        var topMatrix = MatrixOf(top);
        if (!top.ContainsKey(RegistryOperator))
        {
            parts.Add(ReadPart(top, ToFontUnits(topMatrix, null, unitsPerEm)));
            return;
        }
        fontSelect = OffsetOf(top, FontSelectOperator) ?? throw FontException.Damaged();
        var fonts = CffIndex.Read(table, OffsetOf(top, FontArrayOperator) ?? throw FontException.Damaged());
        for (var i = 0; i < fonts.Count; i++)
        {
            var font = ReadDictionary(fonts[i]);
            parts.Add(ReadPart(font, ToFontUnits(topMatrix, MatrixOf(font), unitsPerEm)));
        }
    }

    public GlyphOutline Outline(int glyph)
    {
        if (glyph < 0 || glyph >= charStrings.Count)
            return GlyphOutline.Empty;
        var part = parts.ElementAtOrDefault(PartOf(glyph)) ?? throw FontException.Damaged();
        var interpreter = new CharStringInterpreter(globalSubroutines, part.Subroutines, AccentPart);
        var outline = interpreter.Run(charStrings[glyph]);
        var m = part.Matrix;
        return IsIdentity(m) ? outline : outline.Transform(m[0], m[1], m[2], m[3], m[4], m[5]);
    }

    /// <summary>The drawing of a letter or accent an old "accented letter" ending names by its standard code.</summary>
    private FontData? AccentPart(int standardCode)
    {
        var name = StandardEncoding.NameId(standardCode);
        for (var glyph = 1; name > 0 && glyph < charStrings.Count; glyph++)
        {
            if (NameOf(glyph) == name)
                return charStrings[glyph];
        }
        return null;
    }

    private int NameOf(int glyph)
    {
        if (charset <= LastPredefinedCharset)
            return glyph <= LastIsoAdobeGlyph ? glyph : 0;
        var format = table.U8(charset);
        if (format == 0)
            return table.U16(charset + 1 + 2 * (glyph - 1));
        var step = format == 1 ? 3 : 4;
        var first = 1;
        for (var at = charset + 1; ; at += step)
        {
            var count = 1 + (format == 1 ? table.U8(at + 2) : table.U16(at + 2));
            if (glyph < first + count)
                return table.U16(at) + glyph - first;
            first += count;
        }
    }

    private int PartOf(int glyph)
    {
        if (fontSelect is not { } at)
            return 0;
        switch (table.U8(at))
        {
            case 0:
                return table.U8(at + 1 + glyph);
            case 3:
                var ranges = table.U16(at + 1);
                for (var i = 0; i < ranges; i++)
                {
                    if (glyph < table.U16(at + 3 + 3 * (i + 1)))
                        return table.U8(at + 3 + 3 * i + 2);
                }
                throw FontException.Damaged();
            default:
                throw FontException.Damaged();
        }
    }

    private FontPart ReadPart(Dictionary<int, double[]> dictionary, double[] matrix)
    {
        if (!dictionary.TryGetValue(PrivateOperator, out var location) || location.Length < 2)
            return new FontPart(CffIndex.Empty, matrix);
        var size = ToOffset(location[0]);
        var offset = ToOffset(location[1]);
        var subroutines = OffsetOf(ReadDictionary(table.Slice(offset, size)), SubroutinesOperator);
        return new FontPart(subroutines is { } at ? CffIndex.Read(table, offset + at) : CffIndex.Empty, matrix);
    }

    private static int? OffsetOf(Dictionary<int, double[]> dictionary, int key) =>
        dictionary.TryGetValue(key, out var values) && values.Length > 0 ? ToOffset(values[^1]) : null;

    private static int ToOffset(double value) =>
        value is >= 0 and <= int.MaxValue ? (int)value : throw FontException.Damaged();

    private static double[]? MatrixOf(Dictionary<int, double[]> dictionary) =>
        dictionary.TryGetValue(FontMatrixOperator, out var values) && values.Length == 6 ? values : null;

    // The matrices map to one em; a character-keyed font may split the scaling between two of them.
    private static double[] ToFontUnits(double[]? outer, double[]? inner, double unitsPerEm)
    {
        var matrix = outer is not null && inner is not null
            ? Multiply(inner, outer)
            : inner ?? outer ?? [0.001, 0, 0, 0.001, 0, 0];
        return matrix.Select(value => value * unitsPerEm).ToArray();
    }

    private static double[] Multiply(double[] p, double[] q) =>
    [
        p[0] * q[0] + p[1] * q[2], p[0] * q[1] + p[1] * q[3],
        p[2] * q[0] + p[3] * q[2], p[2] * q[1] + p[3] * q[3],
        p[4] * q[0] + p[5] * q[2] + q[4], p[4] * q[1] + p[5] * q[3] + q[5],
    ];

    private static bool IsIdentity(double[] m) =>
        Math.Abs(m[0] - 1) < 1e-4 && Math.Abs(m[3] - 1) < 1e-4 && m[1] == 0 && m[2] == 0 && m[4] == 0 && m[5] == 0;

    private static Dictionary<int, double[]> ReadDictionary(FontData data)
    {
        var result = new Dictionary<int, double[]>();
        var values = new List<double>();
        for (var at = 0; at < data.Length;)
        {
            var first = data.U8(at++);
            if (first <= 21)
            {
                var key = first == 12 ? 1200 + data.U8(at++) : first;
                result[key] = [.. values];
                values.Clear();
            }
            else
                values.Add(ReadNumber(data, first, ref at));
        }
        return result;
    }

    private static double ReadNumber(FontData data, int first, ref int at)
    {
        switch (first)
        {
            case 28:
                at += 2;
                return data.I16(at - 2);
            case 29:
                at += 4;
                return (int)data.U32(at - 4);
            case 30:
                return ReadDecimal(data, ref at);
            case >= 32 and <= 246:
                return first - 139;
            case >= 247 and <= 250:
                return (first - 247) * 256 + data.U8(at++) + 108;
            case >= 251 and <= 254:
                return -(first - 251) * 256 - data.U8(at++) - 108;
            default:
                throw FontException.Damaged();
        }
    }

    private static double ReadDecimal(FontData data, ref int at)
    {
        string[] digits = ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9", ".", "E", "E-", "", "-"];
        var text = new System.Text.StringBuilder();
        while (true)
        {
            var pair = data.U8(at++);
            foreach (var digit in new[] { pair >> 4, pair & 15 })
            {
                if (digit == 15)
                {
                    return double.TryParse(text.ToString(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var value)
                        ? value
                        : throw FontException.Damaged();
                }
                text.Append(digits[digit]);
            }
        }
    }
}

/// <summary>A CFF list of byte strings.</summary>
internal sealed class CffIndex
{
    private readonly FontData table;
    private readonly int offsetsAt;
    private readonly int offsetSize;

    public static CffIndex Empty { get; } = new(default, 0, 0, 0);

    private CffIndex(FontData table, int count, int offsetsAt, int offsetSize)
    {
        this.table = table;
        this.offsetsAt = offsetsAt;
        this.offsetSize = offsetSize;
        Count = count;
        End = count == 0 ? offsetsAt : DataAt + OffsetAt(count);
    }

    public int Count { get; }

    /// <summary>Where the next structure begins.</summary>
    public int End { get; }

    public FontData this[int index]
    {
        get
        {
            if (index < 0 || index >= Count)
                throw FontException.Damaged();
            var start = OffsetAt(index);
            return table.Slice(DataAt + start, OffsetAt(index + 1) - start);
        }
    }

    private int DataAt => offsetsAt + (Count + 1) * offsetSize - 1;

    public static CffIndex Read(FontData table, int at)
    {
        var count = table.U16(at);
        if (count == 0)
            return new CffIndex(table, 0, at + 2, 0);
        var size = table.U8(at + 2);
        return size is >= 1 and <= 4 ? new CffIndex(table, count, at + 3, size) : throw FontException.Damaged();
    }

    private int OffsetAt(int index)
    {
        var value = 0L;
        for (var i = 0; i < offsetSize; i++)
            value = (value << 8) | (uint)table.U8(offsetsAt + index * offsetSize + i);
        return value <= int.MaxValue ? (int)value : throw FontException.Damaged();
    }
}

/// <summary>Adobe's standard one-byte encoding, as the numbers of its glyph names.</summary>
internal static class StandardEncoding
{
    // Runs of consecutive codes with consecutive names: first code, last code, first name.
    private static readonly (int First, int Last, int Name)[] Runs =
    [
        (32, 126, 1), (161, 175, 96), (177, 180, 111), (182, 189, 115), (191, 191, 123), (193, 200, 124),
        (202, 203, 132), (205, 208, 134), (225, 225, 138), (227, 227, 139), (232, 235, 140), (241, 241, 144),
        (245, 245, 145), (248, 251, 146),
    ];

    public static int NameId(int code)
    {
        foreach (var run in Runs)
        {
            if (code >= run.First && code <= run.Last)
                return run.Name + code - run.First;
        }
        return 0;
    }
}
