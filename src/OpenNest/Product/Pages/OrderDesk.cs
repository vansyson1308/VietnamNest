#nullable enable
using System;
using System.Linq;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product.Pages;

/// <summary>What the order list does to orders, and what each step means for the leftover shelf.</summary>
internal sealed class OrderDesk(ShopSession session)
{
    /// <summary>
    /// Moves an order to another status. Reaching "Đã cắt" shelves its leftovers once; going back before
    /// it takes them off again; cancelling frees the pieces it holds and leaves what was cut as it is.
    /// </summary>
    public Order ChangeStatus(string number, OrderStatus to)
    {
        var order = session.Orders.Load(number);
        if (order.Status == to)
            return order;
        var wasCut = IsOnRecord(number);
        if (IsAfterCut(to) && !wasCut && HasSheets(order))
        {
            var layout = session.LayoutOf(order);
            order = session.MarkCut(order, layout, layout.Offcuts);
        }
        else if (IsBeforeCut(to) && wasCut)
        {
            order = session.UndoCut(order);
        }
        if (to == OrderStatus.Cancelled)
            session.Offcuts.ReleaseAll(number);
        if (order.Status == to)
            return order;
        return order.Status == OrderStatus.Cancelled && IsBeforeCut(to)
            ? session.TakeUpAgain(order with { Status = to })
            : session.Orders.Save(order with { Status = to });
    }

    /// <summary>True when an order lost its sheets because its leftovers went to another one.</summary>
    public static bool LostItsSheets(Order before, Order after) => HasSheets(before) && !HasSheets(after);

    /// <summary>What to ask before the change, or null when it changes nothing but the status.</summary>
    public string? QuestionFor(Order order, OrderStatus to)
    {
        if (order.Status == to)
            return null;
        var wasCut = IsOnRecord(order.Number);
        if (IsAfterCut(to) && !wasCut && HasSheets(order))
        {
            var kept = session.LayoutOf(order).Offcuts.Count;
            var leftovers = kept == 0 ? "Đơn này không còn tấm thừa đáng giữ." : $"{kept} tấm thừa sẽ vào kho.";
            return $"Đơn {order.Number} đã cắt xong? {leftovers}";
        }
        if (IsBeforeCut(to) && wasCut)
        {
            return $"Đưa đơn {order.Number} về \"{StatusText.Of(to)}\"? Tấm thừa của đơn này sẽ ra khỏi kho, "
                + "tấm thừa đơn đã dùng trở lại kho.";
        }
        return to == OrderStatus.Cancelled ? $"Huỷ đơn {order.Number}? Đơn vẫn còn trong danh sách." : null;
    }

    /// <summary>A new order with the same work and prices, not yet accepted or cut.</summary>
    public Order Duplicate(string number)
    {
        var order = session.Orders.Load(number);
        return session.Orders.Create(order with { Status = OrderStatus.Quoted, DueOn = null, CutPlans = [] });
    }

    /// <summary>Takes an order off the list and frees the offcuts it holds.</summary>
    public void Remove(string number)
    {
        session.Orders.Remove(number);
        session.Offcuts.ReleaseAll(number);
    }

    /// <summary>The first sign, or the first part to cut. Empty when its font is not on this computer.</summary>
    public Region PictureOf(Order order)
    {
        if (order.Signs.Count > 0)
            return session.DraftSign(order.Signs[0], order.Customer).Build.Artwork.Outline;
        return order.Laser?.Items.FirstOrDefault()?.Shape ?? Region.Empty;
    }

    /// <summary>Puts a removed order back on the list and holds its leftovers again.</summary>
    public void BringBack(string number)
    {
        session.Orders.BringBack(number);
        var order = session.Orders.Load(number);
        if (IsBeforeCut(order.Status) && HasSheets(order) && !IsOnRecord(number))
            session.TakeUpAgain(order);
    }

    private bool IsOnRecord(string number) =>
        session.Offcuts.Load().Value.Cuts.Any(cut => cut.OrderNumber == number);

    private static bool HasSheets(Order order) => order.CutPlans.Any(plan => plan.Sheets.Count > 0);

    private static bool IsAfterCut(OrderStatus status) => status is OrderStatus.Cut or OrderStatus.Delivered;

    private static bool IsBeforeCut(OrderStatus status) =>
        status is OrderStatus.Quoted or OrderStatus.Accepted or OrderStatus.InProduction;
}
