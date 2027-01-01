#nullable enable
using System.Collections.Generic;
using System.Drawing;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Storage;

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

    /// <summary>Those that still need something done.</summary>
    public static IReadOnlyList<OrderStatus> Open { get; } =
        [OrderStatus.Quoted, OrderStatus.Accepted, OrderStatus.InProduction, OrderStatus.Cut];

    /// <summary>The customer's name, or words that say it is missing.</summary>
    public static string CustomerOf(OrderSummary order) =>
        order.CustomerName.Length > 0 ? order.CustomerName : "Chưa ghi tên";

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
