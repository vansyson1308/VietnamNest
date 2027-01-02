using System.Text;

namespace VietnamNest.Shop.Tests.Fonts;

/// <summary>Big-endian bytes, as fonts store numbers.</summary>
internal sealed class FontBytes
{
    private readonly List<byte> bytes = [];

    public int Length => bytes.Count;

    public FontBytes U8(params int[] values)
    {
        bytes.AddRange(values.Select(value => (byte)value));
        return this;
    }

    public FontBytes U16(params int[] values)
    {
        foreach (var value in values)
            U8((value >> 8) & 0xFF, value & 0xFF);
        return this;
    }

    public FontBytes U32(params long[] values)
    {
        foreach (var value in values)
            U16((int)(value >> 16) & 0xFFFF, (int)value & 0xFFFF);
        return this;
    }

    public FontBytes Add(byte[] more)
    {
        bytes.AddRange(more);
        return this;
    }

    public FontBytes Text(string latin) => Add(Encoding.Latin1.GetBytes(latin));

    public byte[] ToArray() => [.. bytes];
}

/// <summary>
/// Makes small fonts with known shapes: 1000 units to the em, a 700 high block for H, and whatever
/// glyphs and character codes a test asks for.
/// </summary>
internal sealed class TestFontBuilder
{
    public const int CapHeight = 700;

    private readonly List<(byte[] Data, int Advance, int LeftSideBearing)> glyphs = [];
    private readonly SortedDictionary<int, int> characters = new();
    private readonly Dictionary<string, byte[]> extraTables = new();

    public TestFontBuilder()
    {
        AddGlyph(Rectangle(0, 0, 1, 1), 500);
        Map('H', AddGlyph(Rectangle(0, 0, 500, CapHeight), 600));
    }

    public string Family { get; init; } = "Acme Test";

    /// <summary>Microsoft encoding of the character map: 1 Unicode, 0 symbol.</summary>
    public int MapEncoding { get; init; } = 1;

    public int MapFormat { get; init; } = 4;

    /// <summary>The side bearing is where the drawing starts unless a test says otherwise.</summary>
    public int AddGlyph(byte[] data, int advance, int? leftSideBearing = null)
    {
        glyphs.Add((data, advance, leftSideBearing ?? (data.Length > 3 ? (short)((data[2] << 8) | data[3]) : 0)));
        return glyphs.Count - 1;
    }

    public TestFontBuilder Map(int code, int glyph)
    {
        characters[code] = glyph;
        return this;
    }

    public TestFontBuilder Table(string tag, byte[] data)
    {
        extraTables[tag] = data;
        return this;
    }

    public static byte[] Rectangle(int x, int y, int width, int height) =>
        Outline([(x, y, true), (x, y + height, true), (x + width, y + height, true), (x + width, y, true)]);

    public static byte[] Outline(params (int X, int Y, bool IsOnCurve)[][] contours)
    {
        var points = contours.SelectMany(contour => contour).ToList();
        var data = new FontBytes().U16(contours.Length, points.Min(p => p.X), points.Min(p => p.Y),
            points.Max(p => p.X), points.Max(p => p.Y));
        var end = -1;
        foreach (var contour in contours)
            data.U16(end += contour.Length);
        data.U16(0).U8(points.Select(p => p.IsOnCurve ? 1 : 0).ToArray());
        data.U16(Differences(points.Select(p => p.X)));
        data.U16(Differences(points.Select(p => p.Y)));
        return data.ToArray();
    }

    /// <summary>A glyph made of others; each part is its flags, glyph and the rest as 16-bit numbers.</summary>
    public static byte[] Composite(params int[][] parts)
    {
        var data = new FontBytes().U16(-1, 0, 0, 0, 0);
        foreach (var part in parts)
            data.U16(part);
        return data.ToArray();
    }

    public byte[] Build()
    {
        var tables = new SortedDictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["head"] = new FontBytes().U16(1, 0).U32(0, 0, 0x5F0F3CF5).U16(0, 1000).Add(new byte[30]).U16(1, 0)
                .ToArray(),
            ["maxp"] = new FontBytes().U32(0x00010000).U16(glyphs.Count).ToArray(),
            ["hhea"] = new FontBytes().Add(new byte[34]).U16(glyphs.Count).ToArray(),
            ["hmtx"] = Metrics(),
            ["cmap"] = CharacterMap(),
            ["name"] = Names(),
        };
        if (!extraTables.ContainsKey("CFF "))
            (tables["loca"], tables["glyf"]) = Glyphs();
        foreach (var (tag, data) in extraTables)
            tables[tag] = data;
        return Assemble(tables);
    }

    public string Save(string folder, string fileName)
    {
        var path = Path.Combine(folder, fileName);
        File.WriteAllBytes(path, Build());
        return path;
    }

    private static int[] Differences(IEnumerable<int> values)
    {
        var last = 0;
        return values.Select(value =>
        {
            var difference = value - last;
            last = value;
            return difference;
        }).ToArray();
    }

    private byte[] Metrics()
    {
        var data = new FontBytes();
        foreach (var glyph in glyphs)
            data.U16(glyph.Advance, glyph.LeftSideBearing);
        return data.ToArray();
    }

    private (byte[] Loca, byte[] Glyf) Glyphs()
    {
        var (loca, glyf) = (new FontBytes().U32(0), new FontBytes());
        foreach (var glyph in glyphs)
        {
            glyf.Add(glyph.Data);
            loca.U32(glyf.Length);
        }
        return (loca.ToArray(), glyf.ToArray());
    }

    private byte[] CharacterMap()
    {
        var header = new FontBytes().U16(0, 1, 3, MapFormat == 12 ? 10 : MapEncoding).U32(12);
        return header.Add(MapFormat switch
        {
            4 => Segments(),
            6 => Trimmed(),
            12 => Groups(),
            _ => throw new NotSupportedException(),
        }).ToArray();
    }

    private byte[] Segments()
    {
        int[] codes = [.. characters.Keys, 0xFFFF];
        int[] differences = [.. characters.Select(entry => entry.Value - entry.Key), 1];
        var count = codes.Length;
        return new FontBytes().U16(4, 16 + 8 * count, 0, 2 * count, 0, 0, 0)
            .U16(codes).U16(0)
            .U16(codes)
            .U16(differences)
            .U16(new int[count]).ToArray();
    }

    private byte[] Trimmed()
    {
        var (first, last) = (characters.Keys.First(), characters.Keys.Last());
        return new FontBytes().U16(6, 10 + 2 * (last - first + 1), 0, first, last - first + 1)
            .U16(Enumerable.Range(first, last - first + 1).Select(code => characters.GetValueOrDefault(code)).ToArray())
            .ToArray();
    }

    private byte[] Groups()
    {
        var data = new FontBytes().U16(12, 0).U32(16 + 12 * characters.Count, 0, characters.Count);
        foreach (var (code, glyph) in characters)
            data.U32(code, code, glyph);
        return data.ToArray();
    }

    private byte[] Names()
    {
        var family = Encoding.BigEndianUnicode.GetBytes(Family);
        var style = Encoding.BigEndianUnicode.GetBytes("Regular");
        return new FontBytes().U16(0, 2, 30)
            .U16(3, 1, 0x409, 1, family.Length, 0)
            .U16(3, 1, 0x409, 2, style.Length, family.Length)
            .Add(family).Add(style).ToArray();
    }

    private static byte[] Assemble(SortedDictionary<string, byte[]> tables)
    {
        var header = new FontBytes().U32(tables.ContainsKey("CFF ") ? 0x4F54544F : 0x00010000)
            .U16(tables.Count, 0, 0, 0);
        var body = new FontBytes();
        foreach (var (tag, data) in tables)
        {
            header.Text(tag).U32(0, 12 + 16 * tables.Count + body.Length, data.Length);
            body.Add(data).Add(new byte[(4 - data.Length % 4) % 4]);
        }
        return header.Add(body.ToArray()).ToArray();
    }
}
