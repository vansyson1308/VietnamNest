using System.Globalization;
using System.Text;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Storage;

/// <summary>What the order list shows, without opening the order.</summary>
public sealed record OrderSummary
{
    public required string Number { get; init; }

    /// <summary>The first sign or drawing, and how many more there are.</summary>
    public string Title { get; init; } = "";
    public string CustomerName { get; init; } = "";
    public string CustomerPhone { get; init; } = "";
    public OrderStatus Status { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime ChangedAt { get; init; }
    public DateOnly? DueOn { get; init; }
    public long TotalVnd { get; init; }

    public static OrderSummary Of(Order order) => new()
    {
        Number = order.Number,
        Title = TitleOf(order),
        CustomerName = order.Customer.Name,
        CustomerPhone = order.Customer.Phone,
        Status = order.Status,
        CreatedAt = order.CreatedAt,
        ChangedAt = order.ChangedAt,
        DueOn = order.DueOn,
        TotalVnd = order.Quote.TotalVnd,
    };

    private static string TitleOf(Order order)
    {
        var names = order.Signs.Select(QuoteBuilder.NameOf)
            .Concat(order.Laser?.Items.Select(item => item.Name) ?? [])
            .Where(name => name.Length > 0).ToList();
        return names.Count switch
        {
            0 => "",
            1 => names[0],
            _ => $"{names[0]} và {names.Count - 1} mục khác",
        };
    }
}

/// <summary>Which orders to list. Empty fields do not narrow the list.</summary>
public sealed record OrderQuery
{
    /// <summary>Part of the number, customer, phone or title. "ca phe" also finds "Cà Phê".</summary>
    public string Text { get; init; } = "";
    public OrderStatus? Status { get; init; }

    /// <summary>First day the order was made on.</summary>
    public DateOnly? From { get; init; }

    /// <summary>Last day the order was made on, that day included.</summary>
    public DateOnly? To { get; init; }

    public bool Matches(OrderSummary order)
    {
        var day = DateOnly.FromDateTime(order.CreatedAt);
        return (Status is null || order.Status == Status)
            && (From is null || day >= From)
            && (To is null || day <= To)
            && MatchesText(order);
    }

    private bool MatchesText(OrderSummary order)
    {
        var words = Plain(Text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
            return true;
        var all = Plain($"{order.Number} {order.CustomerName} {order.CustomerPhone} {order.Title}");
        var phone = Digits(order.CustomerPhone);
        return words.All(word => all.Contains(word, StringComparison.Ordinal))
            || (Digits(Text) is { Length: >= 4 } digits && phone.Contains(digits, StringComparison.Ordinal));
    }

    private static string Digits(string text) => string.Concat(text.Where(char.IsAsciiDigit));

    /// <summary>Lower case without Vietnamese marks.</summary>
    private static string Plain(string text) => string.Concat(text.Normalize(NormalizationForm.FormD)
        .Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark))
        .ToLowerInvariant().Replace('đ', 'd');
}

/// <summary>The orders found, newest first, and the files that could not be read.</summary>
public sealed record OrderList(IReadOnlyList<OrderSummary> Orders, IReadOnlyList<DataProblem> Problems);
