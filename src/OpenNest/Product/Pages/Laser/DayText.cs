#nullable enable
using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace OpenNest.Product.Pages.Laser;

/// <summary>Reads a day the way it is said on the phone: "20/1", "20-1-2027" or just "20".</summary>
internal static partial class DayText
{
    /// <summary>The day meant, the next one to come when the year or month is left out; null when it is none.</summary>
    public static DateOnly? Parse(string text, DateOnly today)
    {
        var match = Pattern().Match(text.Trim());
        if (!match.Success)
            return null;
        var day = int.Parse(match.Groups["day"].Value, CultureInfo.InvariantCulture);
        if (!match.Groups["month"].Success)
            return NextWithDay(day, today);
        var month = int.Parse(match.Groups["month"].Value, CultureInfo.InvariantCulture);
        if (match.Groups["year"].Success)
        {
            var year = int.Parse(match.Groups["year"].Value, CultureInfo.InvariantCulture);
            return Make(year < 100 ? year + 2000 : year, month, day);
        }
        return Make(today.Year, month, day) is { } thisYear && thisYear >= today
            ? thisYear
            : Make(today.Year + 1, month, day);
    }

    public static string Format(DateOnly? day) => day?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "";

    private static DateOnly? NextWithDay(int day, DateOnly today)
    {
        for (var ahead = 0; ahead < 3; ahead++)
        {
            var month = today.AddDays(1 - today.Day).AddMonths(ahead);
            if (Make(month.Year, month.Month, day) is { } found && found >= today)
                return found;
        }
        return null;
    }

    private static DateOnly? Make(int year, int month, int day) =>
        year is >= 2000 and < 2100 && month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month)
            ? new DateOnly(year, month, day)
            : null;

    [GeneratedRegex(@"^(?<day>\d{1,2})(?:[/.\- ](?<month>\d{1,2})(?:[/.\- ](?<year>\d{4}|\d{2}))?)?$",
        RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
