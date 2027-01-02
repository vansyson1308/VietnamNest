#nullable enable
using System.Globalization;
using System.Linq;
using System.Text;

namespace OpenNest.Product;

/// <summary>Lower case without Vietnamese marks, so "ca phe" finds "Cà Phê".</summary>
internal static class PlainText
{
    public static string Of(string text) => string.Concat(text.Normalize(NormalizationForm.FormD)
        .Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark))
        .ToLowerInvariant().Replace('đ', 'd');

    /// <summary>True when every word of the search is somewhere in the text.</summary>
    public static bool Matches(string text, string search)
    {
        var plain = Of(text);
        return Of(search).Split(' ', System.StringSplitOptions.RemoveEmptyEntries)
            .All(word => plain.Contains(word, System.StringComparison.Ordinal));
    }
}
