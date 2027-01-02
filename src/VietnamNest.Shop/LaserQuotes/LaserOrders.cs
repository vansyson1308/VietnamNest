using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Workflows;

namespace VietnamNest.Shop.LaserQuotes;

/// <summary>Saves what the laser page made, and holds the leftovers it plans on for that order.</summary>
public static class LaserOrders
{
    /// <summary>Saves the order as it is on screen, under a new number when it has none.</summary>
    /// <exception cref="Storage.ShopDataException">The order or a leftover was changed in another window.</exception>
    public static Order Save(ShopSession session, LaserDesk desk, OrderStatus? status = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(desk);
        var order = desk.ToOrder();
        if (status is { } next)
            order = order with { Status = next };
        var saved = order.Number.Length == 0 ? session.Orders.Create(order) : session.Orders.Save(order);
        desk.Saved(saved);
        session.Offcuts.Hold(saved);
        return saved;
    }
}
