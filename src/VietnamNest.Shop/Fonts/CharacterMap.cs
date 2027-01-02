namespace VietnamNest.Shop.Fonts;

/// <summary>Which glyph draws a character: every usable part of the cmap table, best first.</summary>
internal sealed class CharacterMap
{
    private const int SymbolPage = 0xF000;

    private enum Coding
    {
        Unicode,
        Symbol,
        MacRoman,
    }

    private sealed record Subtable(Coding Coding, int Rank, int Format, FontData Data);

    private readonly List<Subtable> subtables = [];

    public CharacterMap(FontData table)
    {
        var count = table.U16(2);
        for (var i = 0; i < count && 4 + 8 * (i + 1) <= table.Length; i++)
        {
            var offset = table.Offset32(4 + 8 * i + 4);
            if (offset > table.Length - 2)
                continue;
            var data = table.From(offset);
            var format = data.U16(0);
            if (format is 0 or 4 or 6 or 12 && Classify(table.U16(4 + 8 * i), table.U16(6 + 8 * i)) is { } found)
                subtables.Add(new Subtable(found.Coding, found.Rank, format, data));
        }
        if (subtables.Count == 0)
            throw new FontException("Font này không có bảng mã chữ dùng được. Chọn font khác.");
        subtables.Sort((a, b) => a.Rank.CompareTo(b.Rank));
    }

    /// <summary>The glyph for a Unicode character, or 0 when the font has none.</summary>
    public int Find(int codePoint)
    {
        foreach (var subtable in subtables)
        {
            var glyph = Find(subtable, codePoint);
            if (glyph != 0)
                return glyph;
        }
        return 0;
    }

    private static (Coding Coding, int Rank)? Classify(int platform, int encoding) => (platform, encoding) switch
    {
        (3, 10) => (Coding.Unicode, 0),
        (3, 1) => (Coding.Unicode, 1),
        (0, 5) => null,
        (0, _) => (Coding.Unicode, 2),
        (3, 0) => (Coding.Symbol, 3),
        (1, 0) => (Coding.MacRoman, 4),
        _ => null,
    };

    private static int Find(Subtable subtable, int codePoint)
    {
        switch (subtable.Coding)
        {
            case Coding.Symbol when codePoint <= 0xFF:
                var glyph = Lookup(subtable, SymbolPage + codePoint);
                return glyph != 0 ? glyph : Lookup(subtable, codePoint);
            case Coding.MacRoman:
                var code = MacRoman.Encode(codePoint);
                return code < 0 ? 0 : Lookup(subtable, code);
            default:
                return Lookup(subtable, codePoint);
        }
    }

    private static int Lookup(Subtable subtable, int code) => subtable.Format switch
    {
        0 => code < 256 && 6 + code < subtable.Data.Length ? subtable.Data.U8(6 + code) : 0,
        4 => code <= 0xFFFF ? LookupSegments(subtable.Data, code) : 0,
        6 => LookupTrimmed(subtable.Data, code),
        _ => LookupGroups(subtable.Data, code),
    };

    private static int LookupTrimmed(FontData data, int code)
    {
        var index = code - data.U16(6);
        return index >= 0 && index < data.U16(8) ? data.U16(10 + 2 * index) : 0;
    }

    private static int LookupSegments(FontData data, int code)
    {
        var count = data.U16(6) / 2;
        var ends = 14;
        var starts = ends + 2 * count + 2;
        var segment = FirstNotBelow(count, i => data.U16(ends + 2 * i), code);
        if (segment == count || data.U16(starts + 2 * segment) > code)
            return 0;
        var delta = data.U16(starts + 2 * (count + segment));
        var offsetAt = starts + 2 * (2 * count + segment);
        var offset = data.U16(offsetAt);
        if (offset is 0 or 0xFFFF)
            return offset == 0 ? (code + delta) & 0xFFFF : 0;
        var glyphAt = offsetAt + offset + 2 * (code - data.U16(starts + 2 * segment));
        var glyph = glyphAt <= data.Length - 2 ? data.U16(glyphAt) : 0;
        return glyph == 0 ? 0 : (glyph + delta) & 0xFFFF;
    }

    private static int LookupGroups(FontData data, int code)
    {
        var count = Math.Min(data.Offset32(12), Math.Max(0, data.Length - 16) / 12);
        var group = FirstNotBelow(count, i => data.U32(16 + 12 * i + 4), code);
        if (group == count)
            return 0;
        var start = data.U32(16 + 12 * group);
        return start > code ? 0 : (int)((data.U32(16 + 12 * group + 8) + code - start) & 0xFFFF);
    }

    private static int FirstNotBelow(int count, Func<int, long> valueAt, int code)
    {
        var (low, high) = (0, count);
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (valueAt(middle) < code)
                low = middle + 1;
            else
                high = middle;
        }
        return low;
    }
}
