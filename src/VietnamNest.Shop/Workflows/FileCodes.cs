using System.Globalization;
using System.Text;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Workflows;

/// <summary>
/// Starts of file names, four characters at most because laser controllers store eight. No two materials
/// share one: their sheets are numbered alike and go in one folder.
/// </summary>
internal static class FileCodes
{
    private const int Longest = 4;

    /// <summary>
    /// "MTS3" for 3 mm milky acrylic. With an order number, "03M3": files of two orders on one USB stick
    /// then never have the same name.
    /// </summary>
    public static string For(SheetMaterial material, string? orderNumber)
    {
        var thickness = new string(PriceText.Number(material.ThicknessMm).Where(char.IsAsciiDigit).ToArray());
        if (orderNumber is { Length: >= 2 })
            return $"{orderNumber[^2..]}{Initials(material.Name)[..1]}{(thickness.TrimStart('0') + "0")[..1]}";
        var digits = thickness[..Math.Min(2, thickness.Length)];
        var letters = Initials(material.Name);
        return letters[..Math.Min(letters.Length, Longest - digits.Length)] + digits;
    }

    /// <summary>The same codes, changed where a code was already taken.</summary>
    public static IReadOnlyList<string> MakeUnique(IEnumerable<string> codes)
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return codes.Select(code =>
        {
            var start = code[..Math.Min(Longest - 1, code.Length)];
            var unique = code;
            for (var last = 'A'; !taken.Add(unique) && last <= 'Z'; last++)
                unique = start + last;
            return unique;
        }).ToList();
    }

    private static string Initials(string name)
    {
        var plain = name.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD)
            .Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark).ToArray();
        var initials = new string(plain).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => char.ToUpperInvariant(word[0])).Where(char.IsAsciiLetterUpper).ToList();
        // The unit at the end is no name.
        if (initials.Count > 1 && name.EndsWith(" mm", StringComparison.Ordinal))
            initials.RemoveAt(initials.Count - 1);
        return initials.Count == 0 ? "V" : string.Concat(initials);
    }
}
