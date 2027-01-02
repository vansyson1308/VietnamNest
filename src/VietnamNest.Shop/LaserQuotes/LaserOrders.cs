using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Workflows;

namespace VietnamNest.Shop.LaserQuotes;

/// <summary>Saves what the laser page made.</summary>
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
        var saved = session.SaveOrder(order);
        desk.Saved(saved);
        return saved;
    }
}
