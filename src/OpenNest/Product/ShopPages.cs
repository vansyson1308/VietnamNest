#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenNest.Product.Pages;

namespace OpenNest.Product;

/// <summary>A page in the side bar and how to make it.</summary>
internal sealed record ShopPageEntry(PageId Id, string Title, IconKind Icon, Func<IShopHost, ShopPage> Create);

/// <summary>Every page of the shop window. A new page needs only a line here.</summary>
internal static class ShopPages
{
    public static IReadOnlyList<ShopPageEntry> All { get; } =
    [
        new(PageId.Home, "Trang chủ", IconKind.Home, host => new HomePage(host)),
        new(PageId.Sign, "Làm biển", IconKind.Sign, host => new SignPage(host)),
        new(PageId.Laser, "Báo giá laser", IconKind.Laser, host => new LaserPage(host)),
        new(PageId.Orders, "Đơn hàng", IconKind.Orders, host => new OrdersPage(host)),
        new(PageId.Offcuts, "Kho tấm thừa", IconKind.Offcuts, host => new OffcutsPage(host)),
        new(PageId.Prices, "Bảng giá", IconKind.Prices, host => new PricesPage(host)),
        new(PageId.Shop, "Thông tin xưởng", IconKind.Shop, host => new ShopInfoPage(host)),
    ];

    public static ShopPageEntry Of(PageId id) => All.First(entry => entry.Id == id);
}
