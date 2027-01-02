#nullable enable
using System;

namespace OpenNest.Product;

/// <summary>Delivery days the way people say them.</summary>
internal static class DueText
{
    /// <summary>"Trễ 2 ngày", "Hôm nay", "Ngày mai", "Còn 5 ngày".</summary>
    public static string Of(DateOnly due, DateOnly today) => (due.DayNumber - today.DayNumber) switch
    {
        < 0 and var late => $"Trễ {-late} ngày",
        0 => "Hôm nay",
        1 => "Ngày mai",
        var days => $"Còn {days} ngày",
    };
}
