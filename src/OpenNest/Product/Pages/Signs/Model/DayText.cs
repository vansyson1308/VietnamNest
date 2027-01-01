#nullable enable
using System;
using System.Globalization;

namespace OpenNest.Product.Pages.Signs.Model;

/// <summary>Reads a day the way people write it: "25/1", "25/01/2027", "25-1-27".</summary>
public static class DayText
{
    private static readonly string[] WithYear = ["d/M/yyyy", "d/M/yy"];

    /// <summary>A day without a year is the next one to come. Null when it is not a day.</summary>
    public static DateOnly? Parse(string text, DateOnly today)
    {
        var plain = text.Trim().Replace('-', '/').Replace('.', '/');
        if (DateOnly.TryParseExact(plain, WithYear, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            return day;
        for (var year = today.Year; year <= today.Year + 1; year++)
        {
            if (DateOnly.TryParseExact($"{plain}/{year}", "d/M/yyyy", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out day) && day >= today)
                return day;
        }
        return null;
    }
}
