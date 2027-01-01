namespace VietnamNest.Shop.Fonts;

/// <summary>The tables of one face in a .ttf, .otf or .ttc file, read without loading the rest of the file.</summary>
internal sealed class FontTables
{
    private const uint Collection = 0x74746366; // ttcf
    private const uint TrueType = 0x00010000;
    private const uint AppleTrueType = 0x74727565; // true
    private const uint OpenType = 0x4F54544F; // OTTO
    private const int MostFaces = 256;
    private const int MostTables = 256;

    private readonly Dictionary<string, FontData> tables = new();

    private FontTables()
    {
    }

    public static int CountFaces(Stream stream)
    {
        var header = ReadBytes(stream, 0, 12);
        if (header.U32(0) != Collection)
            return 1;
        var count = header.Offset32(8);
        return count is > 0 and <= MostFaces ? count : throw FontException.Damaged();
    }

    public static FontTables Read(Stream stream, int faceIndex, IReadOnlyCollection<string> wanted)
    {
        var faces = CountFaces(stream);
        if (faceIndex < 0 || faceIndex >= faces)
            throw new FontException("File font không có kiểu chữ đã chọn. Chọn lại font.");
        var at = ReadBytes(stream, 0, 4).U32(0) == Collection
            ? ReadBytes(stream, 12 + 4 * faceIndex, 4).Offset32(0)
            : 0;
        var header = ReadBytes(stream, at, 12);
        if (header.U32(0) is not (TrueType or AppleTrueType or OpenType))
            throw new FontException("File này không phải font TrueType hoặc OpenType. Chọn file .ttf, .otf hoặc .ttc.");

        var result = new FontTables();
        var count = Math.Min(header.U16(4), MostTables);
        var directory = ReadBytes(stream, at + 12L, count * 16);
        for (var i = 0; i < count; i++)
            result.Add(stream, directory.Slice(16 * i, 16), wanted);
        return result;
    }

    public bool Has(string tag) => tables.ContainsKey(tag);

    public FontData? Find(string tag) => tables.TryGetValue(tag, out var table) ? table : null;

    public FontData Require(string tag) => Find(tag) ?? throw FontException.Damaged();

    private void Add(Stream stream, FontData record, IReadOnlyCollection<string> wanted)
    {
        var tag = System.Text.Encoding.Latin1.GetString(record.Span(0, 4));
        var offset = record.U32(8);
        var length = record.U32(12);
        if (!wanted.Contains(tag) || length == 0 || offset >= stream.Length)
            return;
        // A file cut short still yields what is left; reading past it is caught later.
        var available = Math.Min(Math.Min(length, stream.Length - offset), Array.MaxLength);
        tables[tag] = ReadBytes(stream, offset, (int)available);
    }

    private static FontData ReadBytes(Stream stream, long at, int count)
    {
        if (at + count > stream.Length)
            throw FontException.Damaged();
        var bytes = new byte[count];
        stream.Position = at;
        stream.ReadExactly(bytes);
        return new FontData(bytes);
    }
}
