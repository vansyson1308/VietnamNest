#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Storage;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product.Pages;

/// <summary>An order to hand over soon.</summary>
internal sealed record DueOrder(OrderSummary Order, int DaysLeft);

/// <summary>A leftover with what it is and what it is worth.</summary>
internal sealed record ShelfPiece(Offcut Offcut, string Material, long ValueVnd);

/// <summary>What the first page tells the shop owner, picked from everything saved.</summary>
internal sealed record HomeNews
{
    public const int DaysAhead = 7;
    private const int MostPieces = 20;

    /// <summary>True until the shop has a name to print on quotes.</summary>
    public bool NeedsProfile { get; init; }

    public bool HasSamplePrices { get; init; }
    public IReadOnlyList<OrderSummary> Orders { get; init; } = [];

    /// <summary>Accepted work not handed over, late first, up to <see cref="DaysAhead"/> days from now.</summary>
    public IReadOnlyList<DueOrder> Due { get; init; } = [];

    /// <summary>Free leftovers, dearest first.</summary>
    public IReadOnlyList<ShelfPiece> Offcuts { get; init; } = [];

    /// <summary>Files that could not be read, in words for the person.</summary>
    public IReadOnlyList<string> Problems { get; init; } = [];

    public static HomeNews Read(ShopSession session, DateOnly today)
    {
        var orders = session.Orders.List();
        var shelf = session.Offcuts.Load();
        var profile = session.Profiles.Load();
        var problems = orders.Problems.Concat(
            new[] { shelf.Problem, profile.Problem, session.PriceProblem }.OfType<DataProblem>());
        return Pick(orders.Orders, shelf.Value, profile.Value, session.Prices, today) with
        {
            Problems = problems.Select(problem => problem.Text).ToList(),
        };
    }

    public static HomeNews Pick(IReadOnlyList<OrderSummary> orders, OffcutShelf shelf, ShopProfile profile,
        PriceBook prices, DateOnly today) => new()
        {
            NeedsProfile = string.IsNullOrWhiteSpace(profile.Name),
            HasSamplePrices = prices.IsSample,
            Orders = orders,
            Due = orders.Where(order => IsOpen(order.Status) && order.DueOn is not null)
            .Select(order => new DueOrder(order, order.DueOn!.Value.DayNumber - today.DayNumber))
            .Where(due => due.DaysLeft <= DaysAhead)
            .OrderBy(due => due.DaysLeft).ThenBy(due => due.Order.Number, StringComparer.Ordinal).ToList(),
            Offcuts = shelf.Items.Where(item => item.UsedAt is null && item.ReservedBy is null)
            .Select(item => new ShelfPiece(item,
                SheetColors.NameOf(prices.Material(item.MaterialId)?.Name ?? item.MaterialId, item.Color),
                OffcutStore.ToStock(item, prices).PriceVnd))
            .OrderByDescending(piece => piece.ValueVnd).ThenByDescending(piece => piece.Offcut.Shape.Area)
            .Take(MostPieces).ToList(),
        };

    /// <summary>The customer said yes and is still waiting.</summary>
    private static bool IsOpen(OrderStatus status) =>
        status is OrderStatus.Accepted or OrderStatus.InProduction or OrderStatus.Cut;
}
