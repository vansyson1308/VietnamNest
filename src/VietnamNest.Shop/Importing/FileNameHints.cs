using System.Globalization;
using System.Text.RegularExpressions;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Importing;

/// <summary>
/// What a file name such as "mat bich inox304 3mm x10.dxf" seems to ask for. Only ever a suggestion:
/// the shop confirms each one.
/// </summary>
public sealed record FileNameHints
{
    /// <summary>As the shop would say it: "inox 304", "mica", "thép".</summary>
    public string? Material { get; init; }
    public MaterialFamily? Family { get; init; }
    public double? ThicknessMm { get; init; }
    public int? Quantity { get; init; }

    public bool IsEmpty => Material == null && ThicknessMm == null && Quantity == null;

    private const double ThickestSheet = 40;
    private const int MostPieces = 10_000;
    private const string Number = @"(\d+(?:[.,]\d+)?)";

    private static readonly (Regex Pattern, MaterialFamily Family, string Name)[] Materials =
    [
        (Word("(?:inox|sus|stainless) ?(?:304|201|316|430)? ?(?:guong|bong|8k)"), MaterialFamily.StainlessMirror,
            "inox gương"),
        (Word("(?:inox|sus|stainless) ?(304|201|316|430)?l?"), MaterialFamily.Stainless, "inox"),
        (Word("mica ?guong"), MaterialFamily.AcrylicMirror, "mica gương"),
        (Word("mica|acrylic|pmma"), MaterialFamily.Acrylic, "mica"),
        (Word("fomex|formex|foamex|pvc"), MaterialFamily.Formex, "formex"),
        (Word("alu|aluminum composite|acp"), MaterialFamily.AluComposite, "alu"),
        (Word("nhom|aluminium|al ?(?:5052|6061|1050|1100)|a(?:5052|6061)"), MaterialFamily.Aluminium, "nhôm"),
        (Word("ma kem|ton kem|tole kem|sgcc|galv|zam"), MaterialFamily.Galvanized, "tôn kẽm"),
        (Word("thep|sat|ss400|ct3|q235|q345|a36|spcc|sphc|steel|ton|tole"), MaterialFamily.Steel, "thép"),
        (Word("go|mdf|hdf|plywood|van ep"), MaterialFamily.Wood, "gỗ"),
        (Word("dong|dong thau|brass|copper"), MaterialFamily.Other, "đồng"),
    ];

    private static readonly Regex[] Quantities =
    [
        Make(@"(?<![a-z])(?:sl|so luong|qty|q'?ty)\s*[:=.]?\s*(\d{1,5})(?!\d)"),
        Make(@"(?<![\d.,])(?!(?:201|304|316|430)\D)(\d{1,5})\s*(?:cai|chiec|tam|bo|pcs|pc|sp|con|mieng|ban)(?![a-z])"),
        Make(@"(?<=mm|ly|li)\s*x\s*(\d{1,5})(?![\d.,]*\s*(?:x|mm|ly|li))"),
        Make(@"(?<=^|[^\d\s])\s+x\s*(\d{1,5})(?![\d.,]*\s*(?:x|mm|ly|li))"),
        Make(@"(?<=\s)x(\d{1,5})(?![\d.,]*\s*(?:x|mm|ly|li))"),
    ];

    private static readonly Regex[] Thicknesses =
    [
        Make(@"(?<![a-z])(?:day|do day|thk|t)\s*[:=]?\s*" + Number + @"(?![\d])(?!\s*(?:cai|tam|bo|pcs|con))"),
        Make(@"(?<![\d.,x])(?<!x\s)" + Number + @"\s*(?:mm|ly|li)(?![a-wyz])"),
    ];

    // "100x200x3": the sheet's two sides, then how thick it is.
    private static readonly Regex ThreeSides = Make(@"(?<![\d.,])" + Number + @"\s*x\s*" + Number + @"\s*x\s*" + Number
        + @"(?![\d.,])");

    // Diameters and radii carry "mm" too.
    private static readonly Regex Round = Make(@"(?<![a-z])(?:phi|fi|d|r|o|lo)\s*" + Number + @"\s*(?:mm)?(?![a-z\d])");

    /// <summary>Reads the name only; the file need not exist.</summary>
    public static FileNameHints Read(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        var name = VietnameseText.Plain(Path.GetFileNameWithoutExtension(fileName)).Replace('_', ' ').Replace('-', ' ')
            .Replace('×', 'x').Replace('ø', 'd');
        var (material, family) = MaterialIn(name);
        return new FileNameHints
        {
            Material = material,
            Family = family,
            ThicknessMm = ThicknessIn(Round.Replace(name, " ")),
            Quantity = QuantityIn(name),
        };
    }

    private static (string?, MaterialFamily?) MaterialIn(string name)
    {
        foreach (var (pattern, family, said) in Materials)
        {
            var match = pattern.Match(name);
            if (match.Success)
                return (match.Groups[1].Success ? $"{said} {match.Groups[1].Value}" : said, family);
        }
        return (null, null);
    }

    private static double? ThicknessIn(string name)
    {
        foreach (var pattern in Thicknesses)
        {
            var match = pattern.Match(name);
            if (match.Success && Parse(match.Groups[1].Value) is > 0 and <= ThickestSheet and var thickness)
                return thickness;
        }

        var sides = ThreeSides.Match(name);
        if (!sides.Success)
            return null;
        var smallest = Enumerable.Range(1, 3).Min(i => Parse(sides.Groups[i].Value));
        return smallest is > 0 and <= 30 ? smallest : null;
    }

    private static int? QuantityIn(string name)
    {
        foreach (var pattern in Quantities)
        {
            var match = pattern.Match(name);
            if (match.Success && (int)Parse(match.Groups[1].Value) is > 0 and <= MostPieces and var count)
                return count;
        }
        return null;
    }

    private static double Parse(string text) =>
        double.Parse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture);

    private static Regex Word(string words) => Make($"(?<![a-z])(?:{words})(?![a-z])");

    private static Regex Make(string pattern) => new(pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
}
