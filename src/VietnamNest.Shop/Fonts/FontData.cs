namespace VietnamNest.Shop.Fonts;

/// <summary>Big-endian bytes of one font table. Reading outside them reports a damaged font.</summary>
internal readonly struct FontData
{
    private readonly byte[] bytes;
    private readonly int start;

    public FontData(byte[] bytes) : this(bytes, 0, bytes.Length)
    {
    }

    private FontData(byte[] bytes, int start, int length)
    {
        this.bytes = bytes;
        this.start = start;
        Length = length;
    }

    public int Length { get; }

    public int U8(int at) => bytes[Check(at, 1)];

    public int I8(int at) => (sbyte)bytes[Check(at, 1)];

    public int U16(int at)
    {
        var i = Check(at, 2);
        return (bytes[i] << 8) | bytes[i + 1];
    }

    public int I16(int at) => (short)U16(at);

    public uint U32(int at) => ((uint)U16(at) << 16) | (uint)U16(at + 2);

    /// <summary>A 32-bit offset or count; one past two billion can only be damage.</summary>
    public int Offset32(int at)
    {
        var value = U32(at);
        return value <= int.MaxValue ? (int)value : throw FontException.Damaged();
    }

    public FontData From(int at) => new(bytes, Check(at, 0), Length - at);

    public FontData Slice(int at, int length) =>
        length >= 0 ? new FontData(bytes, Check(at, length), length) : throw FontException.Damaged();

    public ReadOnlySpan<byte> Span(int at, int length) =>
        length >= 0 ? bytes.AsSpan(Check(at, length), length) : throw FontException.Damaged();

    private int Check(int at, int count)
    {
        if (at < 0 || count > Length - at)
            throw FontException.Damaged();
        return start + at;
    }
}
