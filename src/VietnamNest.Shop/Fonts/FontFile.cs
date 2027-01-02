using Clipper2Lib;

namespace VietnamNest.Shop.Fonts;

/// <summary>How a font can write Vietnamese typed as Unicode.</summary>
public enum VietnameseSupport
{
    /// <summary>Some accented letters are missing.</summary>
    None,

    /// <summary>Every accented letter, ready drawn or put together from a letter and its marks.</summary>
    FullUnicode,

    /// <summary>An old VNI font: an accent is a second character after its letter.</summary>
    Vni,

    /// <summary>An old TCVN3 (ABC) font, ".Vn…": one byte per letter, accented capitals in its "…H" font.</summary>
    Tcvn3,
}

/// <summary>One face of a .ttf, .otf or .ttc file. Lengths are in font units. Safe to share between threads.</summary>
public sealed class FontFile
{
    internal static readonly string[] ListingTables = ["cmap", "name", "OS/2"];

    private static readonly string[] AllTables =
        ["head", "maxp", "hhea", "hmtx", "cmap", "name", "OS/2", "loca", "glyf", "CFF ", "CFF2", "kern", "GPOS"];

    private readonly FontData advances;
    private readonly int advanceCount;
    private readonly GlyfTable? trueType;
    private readonly CffTable? postScript;
    private readonly KernTable? kern;
    private readonly PositionTable? positions;
    private readonly Lazy<double> capHeight;

    private FontFile(FontTables tables, string fallbackFamily)
    {
        var head = tables.Require("head");
        UnitsPerEm = head.U16(18);
        if (UnitsPerEm is < 16 or > 16384)
            throw FontException.Damaged();
        GlyphCount = tables.Require("maxp").U16(4);
        advances = tables.Require("hmtx");
        advanceCount = Math.Min(tables.Require("hhea").U16(34), advances.Length / 4);
        if (advanceCount == 0 || GlyphCount == 0)
            throw FontException.Damaged();

        Characters = new CharacterMap(tables.Require("cmap"));
        var details = FontDetails.Read(tables, fallbackFamily);
        (Family, Style, FullName) = (details.Names.Family, details.Names.Style, details.Names.FullName);
        (Weight, IsItalic, StatedCapHeight) = (details.Weight, details.IsItalic, details.CapHeight);
        Vietnamese = LetterComposer.SupportOf(Characters, Family);

        if (tables.Find("glyf") is { } glyf)
            trueType = new GlyfTable(tables.Require("loca"), glyf, head.I16(50) != 0, LeftSideBearing);
        else if (tables.Find("CFF ") is { } cff)
            postScript = new CffTable(cff, UnitsPerEm);
        else
            throw new FontException(tables.Has("CFF2")
                ? "Font nhiều độ đậm (variable) kiểu CFF2 chưa dùng được. Chọn bản .ttf hoặc .otf thường của font này."
                : "Font này không có nét vẽ dạng đường cong. Chọn font khác.");

        positions = Optional(tables.Find("GPOS"), data => new PositionTable(data));
        kern = positions is { HasPairs: true } ? null : Optional(tables.Find("kern"), data => new KernTable(data));
        capHeight = new Lazy<double>(MeasureCapHeight);
    }

    public string Family { get; }
    public string Style { get; }
    public string FullName { get; }

    /// <summary>400 is regular, 700 bold.</summary>
    public int Weight { get; }

    public bool IsItalic { get; }
    public int UnitsPerEm { get; }
    public int GlyphCount { get; }
    public VietnameseSupport Vietnamese { get; }

    /// <summary>Height of a plain capital, measured on the letter H itself.</summary>
    public double CapHeight => capHeight.Value;

    /// <summary>What the OS/2 table claims, often wrong; zero when it says nothing.</summary>
    internal double StatedCapHeight { get; }

    internal CharacterMap Characters { get; }

    public static FontFile Open(string path, int faceIndex = 0)
    {
        try
        {
            using var stream = OpenShared(path);
            return Read(stream, faceIndex, Path.GetFileNameWithoutExtension(path));
        }
        catch (Exception error) when (IsFileError(error))
        {
            throw new FontException(
                $"Không mở được file font {Path.GetFileName(path)}. Xem file còn đó không, hoặc chọn font khác.");
        }
    }

    public static FontFile Read(Stream stream, int faceIndex = 0, string fallbackFamily = "Font không tên") =>
        new(FontTables.Read(stream, faceIndex, AllTables), fallbackFamily);

    /// <summary>The glyph for a Unicode character, or 0 when the font has none.</summary>
    public int GlyphIndex(int codePoint)
    {
        var glyph = Characters.Find(codePoint);
        return glyph < GlyphCount ? glyph : 0;
    }

    public double Advance(int glyph) => advances.U16(4 * Math.Clamp(glyph, 0, advanceCount - 1));

    /// <summary>What the font adds between two neighbors; mostly negative.</summary>
    public double Kerning(int left, int right)
    {
        try
        {
            return positions is { HasPairs: true } ? positions.Kerning(left, right) : kern?.Find(left, right) ?? 0;
        }
        catch (FontException)
        {
            // A damaged spacing list only loses the spacing.
            return 0;
        }
    }

    /// <summary>The glyph's curves. Throws <see cref="FontException"/> when the drawing is damaged.</summary>
    public GlyphOutline Outline(int glyph)
    {
        if (glyph < 0 || glyph >= GlyphCount)
            return GlyphOutline.Empty;
        return trueType?.Outline(glyph) ?? postScript!.Outline(glyph);
    }

    /// <summary>Where a combining mark goes on a letter or on another mark; null when the font does not say.</summary>
    internal PointD? MarkPlace(int target, int mark, bool isOnMark)
    {
        try
        {
            return isOnMark ? positions?.MarkOnMark(target, mark) : positions?.MarkOnLetter(target, mark);
        }
        catch (FontException)
        {
            return null;
        }
    }

    internal static FileStream OpenShared(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    internal static bool IsFileError(Exception error) => error is IOException or UnauthorizedAccessException
        or ArgumentException or NotSupportedException or System.Security.SecurityException;

    private static T? Optional<T>(FontData? table, Func<FontData, T> read) where T : class
    {
        try
        {
            return table is { } data ? read(data) : null;
        }
        catch (FontException)
        {
            return null;
        }
    }

    private int LeftSideBearing(int glyph)
    {
        var at = glyph < advanceCount ? 4 * glyph + 2 : 4 * advanceCount + 2 * (glyph - advanceCount);
        return at + 2 <= advances.Length ? advances.I16(at) : 0;
    }

    private double MeasureCapHeight()
    {
        foreach (var letter in "HIEX")
        {
            var points = Outline(GlyphIndex(letter)).Flatten(UnitsPerEm / 2000.0).SelectMany(path => path).ToList();
            if (GlyphIndex(letter) != 0 && points.Count > 0 && points.Max(p => p.y) > points.Min(p => p.y))
                return points.Max(p => p.y) - points.Min(p => p.y);
        }
        return StatedCapHeight > 0 ? StatedCapHeight : 0.7 * UnitsPerEm;
    }
}

/// <summary>What a font says about itself, as far as a list of fonts needs it.</summary>
internal sealed record FontDetails(FontNames Names, int Weight, bool IsItalic, double CapHeight)
{
    private const int NormalWeight = 400;
    private const int FirstVersionWithCapHeight = 2;

    public static FontDetails Read(FontTables tables, string fallbackFamily)
    {
        var names = ReadNames(tables, fallbackFamily);
        if (tables.Find("OS/2") is not { Length: >= 64 } style)
            return new FontDetails(names, NormalWeight, false, 0);
        var weight = style.U16(4);
        var capHeight = style.U16(0) >= FirstVersionWithCapHeight && style.Length >= 90 ? style.I16(88) : 0;
        return new FontDetails(names, weight is >= 1 and <= 1000 ? weight : NormalWeight,
            (style.U16(62) & 1) != 0, capHeight);
    }

    private static FontNames ReadNames(FontTables tables, string fallbackFamily)
    {
        try
        {
            return FontNames.Read(tables.Find("name"), fallbackFamily);
        }
        catch (FontException)
        {
            return FontNames.Read(null, fallbackFamily);
        }
    }
}
