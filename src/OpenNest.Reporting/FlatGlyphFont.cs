using System.Buffers.Binary;
using System.Text;

namespace OpenNest.Reporting;

/// <summary>
/// Rewrites a TrueType font so that no letter is built from a letter that is itself built from parts. When
/// PDFsharp embeds only the letters used, it keeps the parts of a letter but not the parts of those parts:
/// "ệ" would print without its circumflex, and "Ệ" without its E.
/// </summary>
internal static class FlatGlyphFont
{
    private const ushort ArgumentsAreWords = 0x0001;
    private const ushort ArgumentsAreOffsets = 0x0002;
    private const ushort HasScale = 0x0008;
    private const ushort HasTwoScales = 0x0040;
    private const ushort HasMatrix = 0x0080;
    private const ushort HasTransform = HasScale | HasTwoScales | HasMatrix;
    private const ushort MoreComponents = 0x0020;
    private const ushort HasInstructions = 0x0100;
    private const ushort UsesMyMetrics = 0x0200;

    private const int GlyphHeaderLength = 10;
    private const int TableRecordLength = 16;
    private const int ChecksumAdjustment = 8;
    private const int LocationFormat = 50;
    private const int GlyphCount = 4;
    private const int MostComponents = 28;
    private const uint WholeFontChecksum = 0xB1B0AFBA;

    private readonly record struct Component(ushort Flags, ushort Glyph, short X, short Y);

    /// <summary>The same font when there is nothing to change or a part is scaled, which no bundled font has.</summary>
    internal static byte[] Flatten(byte[] font)
    {
        var tables = ReadTables(font);
        var glyphs = ReadGlyphs(tables);
        var most = 0;
        var flat = new byte[glyphs.Length][];
        for (var glyph = 0; glyph < glyphs.Length; glyph++)
        {
            flat[glyph] = glyphs[glyph].ToArray();
            if (!IsNested(glyphs, glyphs[glyph].Span))
                continue;
            var parts = Expand(glyphs, glyph, 0, 0);
            if (parts is null)
                return font;
            flat[glyph] = Write(glyphs[glyph].Span[..GlyphHeaderLength], parts);
            most = System.Math.Max(most, parts.Count);
        }
        if (most == 0)
            return font;
        (tables["glyf"], tables["loca"]) = Pack(flat);
        WriteInt16(tables["head"], LocationFormat, 1);
        if (most > ReadUInt16(tables["maxp"], MostComponents))
            WriteInt16(tables["maxp"], MostComponents, (short)most);
        return Assemble(font, tables);
    }

    private static bool IsComposite(ReadOnlySpan<byte> glyph) =>
        glyph.Length > 0 && BinaryPrimitives.ReadInt16BigEndian(glyph) < 0;

    private static bool IsNested(ReadOnlyMemory<byte>[] glyphs, ReadOnlySpan<byte> glyph) =>
        IsComposite(glyph) && Components(glyph).Any(part => IsComposite(glyphs[part.Glyph].Span));

    /// <summary>
    /// The simple parts of a glyph with their places added up; null when one is scaled or aligned by points.
    /// </summary>
    private static List<Component>? Expand(ReadOnlyMemory<byte>[] glyphs, int glyph, int x, int y)
    {
        var result = new List<Component>();
        foreach (var part in Components(glyphs[glyph].Span))
        {
            if ((part.Flags & HasTransform) != 0 || (part.Flags & ArgumentsAreOffsets) == 0)
                return null;
            var moved = part with { X = (short)(x + part.X), Y = (short)(y + part.Y) };
            if (!IsComposite(glyphs[part.Glyph].Span))
            {
                result.Add(moved);
                continue;
            }
            if (Expand(glyphs, part.Glyph, moved.X, moved.Y) is not { } inner)
                return null;
            // Only the part whose width the whole letter takes may pass that on.
            var keepsMetrics = (part.Flags & UsesMyMetrics) != 0;
            result.AddRange(keepsMetrics
                ? inner
                : inner.Select(one => one with { Flags = (ushort)(one.Flags & ~UsesMyMetrics) }));
        }
        return result;
    }

    private static List<Component> Components(ReadOnlySpan<byte> glyph)
    {
        var result = new List<Component>();
        var at = GlyphHeaderLength;
        ushort flags;
        do
        {
            flags = ReadUInt16(glyph, at);
            var part = ReadUInt16(glyph, at + 2);
            at += 4;
            short x, y;
            if ((flags & ArgumentsAreWords) != 0)
            {
                (x, y) = ((short)ReadUInt16(glyph, at), (short)ReadUInt16(glyph, at + 2));
                at += 4;
            }
            else
            {
                (x, y) = ((sbyte)glyph[at], (sbyte)glyph[at + 1]);
                at += 2;
            }
            at += (flags & HasScale) != 0 ? 2 : (flags & HasTwoScales) != 0 ? 4 : (flags & HasMatrix) != 0 ? 8 : 0;
            result.Add(new Component(flags, part, x, y));
        }
        while ((flags & MoreComponents) != 0);
        return result;
    }

    // Hinting of the whole letter is dropped: it was written for the nested parts.
    private static byte[] Write(ReadOnlySpan<byte> header, List<Component> parts)
    {
        var result = new byte[GlyphHeaderLength + 8 * parts.Count];
        header.CopyTo(result);
        for (var i = 0; i < parts.Count; i++)
        {
            var at = GlyphHeaderLength + 8 * i;
            var flags = parts[i].Flags & ~(HasInstructions | MoreComponents) | ArgumentsAreWords;
            if (i < parts.Count - 1)
                flags |= MoreComponents;
            WriteInt16(result, at, (short)flags);
            WriteInt16(result, at + 2, (short)parts[i].Glyph);
            WriteInt16(result, at + 4, parts[i].X);
            WriteInt16(result, at + 6, parts[i].Y);
        }
        return result;
    }

    private static Dictionary<string, byte[]> ReadTables(byte[] font)
    {
        var result = new Dictionary<string, byte[]>();
        for (var i = 0; i < ReadUInt16(font, 4); i++)
        {
            var record = font.AsSpan(12 + i * TableRecordLength, TableRecordLength);
            var start = (int)BinaryPrimitives.ReadUInt32BigEndian(record[8..]);
            var length = (int)BinaryPrimitives.ReadUInt32BigEndian(record[12..]);
            result[Encoding.ASCII.GetString(record[..4])] = font.AsSpan(start, length).ToArray();
        }
        return result;
    }

    private static ReadOnlyMemory<byte>[] ReadGlyphs(Dictionary<string, byte[]> tables)
    {
        var (data, places) = (tables["glyf"], tables["loca"]);
        var isLong = ReadUInt16(tables["head"], LocationFormat) != 0;
        return Enumerable.Range(0, ReadUInt16(tables["maxp"], GlyphCount))
            .Select(glyph => (ReadOnlyMemory<byte>)data.AsMemory(PlaceOf(glyph)..PlaceOf(glyph + 1))).ToArray();

        int PlaceOf(int glyph) => isLong
            ? (int)BinaryPrimitives.ReadUInt32BigEndian(places.AsSpan(4 * glyph))
            : 2 * ReadUInt16(places, 2 * glyph);
    }

    private static (byte[] Glyphs, byte[] Places) Pack(byte[][] glyphs)
    {
        var data = new MemoryStream();
        var places = new byte[4 * (glyphs.Length + 1)];
        for (var glyph = 0; glyph < glyphs.Length; glyph++)
        {
            data.Write(glyphs[glyph]);
            while (data.Length % 4 != 0)
                data.WriteByte(0);
            BinaryPrimitives.WriteUInt32BigEndian(places.AsSpan(4 * (glyph + 1)), (uint)data.Length);
        }
        return (data.ToArray(), places);
    }

    private static byte[] Assemble(byte[] original, Dictionary<string, byte[]> tables)
    {
        BinaryPrimitives.WriteUInt32BigEndian(tables["head"].AsSpan(ChecksumAdjustment), 0);
        var directory = 12 + tables.Count * TableRecordLength;
        var font = new byte[directory + tables.Values.Sum(table => Padded(table.Length))];
        original.AsSpan(0, 12).CopyTo(font);
        var (record, start, head) = (12, directory, 0);
        foreach (var (name, table) in tables.OrderBy(table => table.Key, StringComparer.Ordinal))
        {
            table.CopyTo(font, start);
            Encoding.ASCII.GetBytes(name, font.AsSpan(record));
            var padded = font.AsSpan(start, Padded(table.Length));
            BinaryPrimitives.WriteUInt32BigEndian(font.AsSpan(record + 4), Checksum(padded));
            BinaryPrimitives.WriteUInt32BigEndian(font.AsSpan(record + 8), (uint)start);
            BinaryPrimitives.WriteUInt32BigEndian(font.AsSpan(record + 12), (uint)table.Length);
            if (name == "head")
                head = start;
            (record, start) = (record + TableRecordLength, start + padded.Length);
        }
        BinaryPrimitives.WriteUInt32BigEndian(font.AsSpan(head + ChecksumAdjustment),
            unchecked(WholeFontChecksum - Checksum(font)));
        return font;
    }

    private static int Padded(int length) => (length + 3) / 4 * 4;

    private static uint Checksum(ReadOnlySpan<byte> data)
    {
        var sum = 0u;
        for (var i = 0; i < data.Length; i += 4)
            sum = unchecked(sum + BinaryPrimitives.ReadUInt32BigEndian(data[i..]));
        return sum;
    }

    private static ushort ReadUInt16(ReadOnlySpan<byte> data, int at) =>
        BinaryPrimitives.ReadUInt16BigEndian(data[at..]);

    private static void WriteInt16(byte[] data, int at, short value) =>
        BinaryPrimitives.WriteInt16BigEndian(data.AsSpan(at), value);
}
