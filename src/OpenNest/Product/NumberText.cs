#nullable enable
using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpenNest.Product;

/// <summary>Reads lengths and other plain numbers the way people type them.</summary>
internal static partial class NumberText
{
    /// <summary>
    /// Reads "12,5", "12.5", "2 440" or "1,220.5"; the last separator is the decimal one. In millimeters
    /// "30cm" and "1.2m" are read too. Null when it is not a number.
    /// </summary>
    public static double? Parse(string text, string unit = "")
    {
        var match = Pattern().Match(text.Trim().ToLowerInvariant());
        if (!match.Success)
            return null;
        if (FactorOf(match.Groups["unit"].Value, unit.ToLowerInvariant()) is not { } factor)
            return null;
        var digits = string.Concat(match.Groups["number"].Value.Where(character => !char.IsWhiteSpace(character)));
        var point = digits.LastIndexOfAny(['.', ',']);
        if (point >= 0)
        {
            var whole = digits[..point].Replace(".", "").Replace(",", "");
            digits = $"{whole}.{digits[(point + 1)..]}";
        }
        return double.TryParse(digits, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var value)
            ? System.Math.Round(value * factor, 6)
            : null;
    }

    /// <summary>A point for decimals and no thousands separator, as drawings and machines show lengths.</summary>
    public static string Format(double value, int decimals) =>
        System.Math.Round(value, decimals, MidpointRounding.AwayFromZero)
            .ToString("0." + new string('#', decimals), CultureInfo.InvariantCulture);

    private static double? FactorOf(string typed, string unit)
    {
        if (typed.Length == 0 || typed == unit)
            return 1;
        if (unit != "mm")
            return null;
        return typed switch
        {
            "cm" => 10,
            "m" => 1000,
            _ => null,
        };
    }

    [GeneratedRegex(@"^(?<number>[-+]?[\d\s]*[\d.,][\d\s.,]*)\s*(?<unit>[^\d\s.,]*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
