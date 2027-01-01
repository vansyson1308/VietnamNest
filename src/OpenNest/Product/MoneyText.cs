#nullable enable
using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpenNest.Product;

/// <summary>Reads and writes money the way shops say it: "1.5tr", "1tr5", "250k", "1.500.000".</summary>
internal static partial class MoneyText
{
    private const string Units = "(?<unit>k|nghìn|nghin|ngàn|ngan|ng|n|triệu|trieu|tr|tỷ|tỉ|ty|ti)";

    // Above this the amount is a slip of the finger, and sums of it could overflow.
    private const decimal Largest = 1_000_000_000_000;

    private static readonly NumberFormatInfo Dots = new() { NumberGroupSeparator = ".", NumberDecimalSeparator = "," };

    /// <summary>Whole dong, or null when the text is not an amount.</summary>
    public static long? Parse(string text)
    {
        var plain = string.Concat(text.ToLowerInvariant().Where(character => !char.IsWhiteSpace(character)));
        plain = Currency().Replace(plain, "");
        var amount = ParsePlain(plain) ?? ParseShort(plain);
        return amount is >= 0 and <= Largest ? (long)System.Math.Round(amount.Value, MidpointRounding.AwayFromZero)
            : null;
    }

    /// <summary>"1.500.000", without the currency sign.</summary>
    public static string Format(long vnd) => vnd.ToString("#,##0", Dots);

    /// <summary>Digits alone, or digits grouped by thousands.</summary>
    private static decimal? ParsePlain(string text) =>
        Grouped().IsMatch(text) && decimal.TryParse(string.Concat(text.Where(char.IsAsciiDigit)), NumberStyles.None,
            CultureInfo.InvariantCulture, out var value)
            ? value
            : null;

    /// <summary>A number with a unit; digits after the unit are its decimals, so "1tr25" is 1,250,000.</summary>
    private static decimal? ParseShort(string text)
    {
        var match = Short().Match(text);
        if (!match.Success)
            return null;
        var head = match.Groups["head"].Value.Replace(',', '.');
        var tail = match.Groups["tail"].Value;
        if (tail.Length > 0)
        {
            if (head.Contains('.'))
                return null;
            head = $"{head}.{tail}";
        }
        return decimal.TryParse(head, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
            ? number * UnitOf(match.Groups["unit"].Value)
            : null;
    }

    private static decimal UnitOf(string unit) => unit switch
    {
        "k" or "n" or "ng" or "nghìn" or "ngàn" or "nghin" or "ngan" => 1_000,
        "tỷ" or "tỉ" or "ty" or "ti" => 1_000_000_000,
        _ => 1_000_000,
    };

    [GeneratedRegex(@"(đồng|đ|vnđ|vnd)$", RegexOptions.CultureInvariant)]
    private static partial Regex Currency();

    [GeneratedRegex(@"^(\d+|\d{1,3}([.,]\d{3})+)$", RegexOptions.CultureInvariant)]
    private static partial Regex Grouped();

    [GeneratedRegex(@"^(?<head>\d+([.,]\d+)?)" + Units + @"(?<tail>\d{0,3})$",
        RegexOptions.CultureInvariant)]
    private static partial Regex Short();
}
