#nullable enable
using System;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product;

/// <summary>The pages of the shop window, in the order of the side bar.</summary>
internal enum PageId
{
    Home,
    Sign,
    Laser,
    Orders,
    Offcuts,
    Prices,
    Shop,
}

/// <summary>What a page may ask of the window it is in.</summary>
internal interface IShopHost
{
    ShopSession Session { get; }

    /// <summary>Goes to a page as it was left. Does nothing when the page on screen asks to stay.</summary>
    void GoTo(PageId page);

    /// <summary>Opens <see cref="PageId.Sign"/> or <see cref="PageId.Laser"/> on a new, empty order.</summary>
    void StartNew(PageId page);

    /// <summary>Opens a saved order on the page that made it.</summary>
    void OpenOrder(Order order);

    /// <summary>Says shortly that something was done, with one optional action such as "Hoàn tác".</summary>
    void Toast(string text, string? actionText = null, Action? onAction = null);
}
