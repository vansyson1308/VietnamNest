#nullable enable
using System.Collections.Generic;
using System.Drawing;
using VietnamNest.Shop.Orders;

namespace OpenNest.Product;

/// <summary>How an order's status reads and looks everywhere in the app.</summary>
internal static class StatusText
{
    /// <summary>In the order an order goes through them.</summary>
    public static IReadOnlyList<OrderStatus> All { get; } =
    [
        OrderStatus.Quoted, OrderStatus.Accepted, OrderStatus.InProduction, OrderStatus.Cut, OrderStatus.Delivered,
        OrderStatus.Cancelled,
    ];

    public static string Of(OrderStatus status) => status switch
    {
        OrderStatus.Quoted => "Đã báo giá",
        OrderStatus.Accepted => "Khách chốt",
        OrderStatus.InProduction => "Đang làm",
        OrderStatus.Cut => "Đã cắt",
        OrderStatus.Delivered => "Đã giao",
        _ => "Đã huỷ",
    };

    public static (Color Text, Color Back) ColorsOf(OrderStatus status) => status switch
    {
        OrderStatus.Quoted => (Theme.Muted, Theme.Sunken),
        OrderStatus.Accepted or OrderStatus.InProduction => (Theme.Accent, Theme.AccentSoft),
        OrderStatus.Cut or OrderStatus.Delivered => (Theme.Good, Theme.GoodSoft),
        _ => (Theme.Problem, Theme.ProblemSoft),
    };
}
