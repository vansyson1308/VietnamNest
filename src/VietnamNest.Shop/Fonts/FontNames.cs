namespace VietnamNest.Shop.Fonts;

/// <summary>Family, style and full name from the name table, in English where the font has it.</summary>
internal sealed record FontNames(string Family, string Style, string FullName)
{
    private const int FamilyId = 1;
    private const int StyleId = 2;
    private const int FullNameId = 4;
    private const int TypographicFamilyId = 16;
    private const int TypographicStyleId = 17;
    private const int Unranked = int.MaxValue;

    public static FontNames Read(FontData? table, string fallbackFamily)
    {
        var names = table is { } data ? ReadRecords(data) : new Dictionary<int, string>();
        var family = Pick(names, TypographicFamilyId, FamilyId) ?? fallbackFamily;
        var style = Pick(names, TypographicStyleId, StyleId) ?? "Regular";
        return new FontNames(family, style, Pick(names, FullNameId) ?? $"{family} {style}");
    }

    private static string? Pick(Dictionary<int, string> names, params int[] ids)
    {
        foreach (var id in ids)
        {
            if (names.TryGetValue(id, out var name))
                return name;
        }
        return null;
    }

    private static Dictionary<int, string> ReadRecords(FontData table)
    {
        var best = new Dictionary<int, (int Rank, string Text)>();
        var count = table.U16(2);
        var storage = table.U16(4);
        for (var i = 0; i < count && 6 + 12 * (i + 1) <= table.Length; i++)
        {
            var record = table.Slice(6 + 12 * i, 12);
            var id = record.U16(6);
            var rank = Rank(record.U16(0), record.U16(2), record.U16(4));
            if (rank == Unranked || (best.TryGetValue(id, out var known) && known.Rank <= rank))
                continue;
            if (ReadText(table, storage + record.U16(10), record.U16(8), record.U16(0)) is { } text)
                best[id] = (rank, text);
        }
        return best.ToDictionary(entry => entry.Key, entry => entry.Value.Text);
    }

    // Windows English first, then any Windows language, then the older systems.
    private static int Rank(int platform, int encoding, int language) => (platform, encoding, language) switch
    {
        (3, 1 or 10, 0x409) => 0,
        (3, 0, 0x409) => 1,
        (3, 1 or 10, _) => 2,
        (3, 0, _) => 3,
        (0, _, _) => 4,
        (1, 0, 0) => 5,
        (1, 0, _) => 6,
        _ => Unranked,
    };

    private static string? ReadText(FontData table, int at, int length, int platform)
    {
        if (at + length > table.Length)
            return null;
        var bytes = table.Span(at, length);
        var text = platform == 1 ? MacRoman.Decode(bytes) : System.Text.Encoding.BigEndianUnicode.GetString(bytes);
        text = text.Replace("\0", "").Trim();
        return text.Length > 0 ? text : null;
    }
}
