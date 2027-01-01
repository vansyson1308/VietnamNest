#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Storage;

namespace OpenNest.Product.Pages.Signs.Model;

/// <summary>A customer seen on an earlier order.</summary>
public sealed record KnownCustomer(string Name, string Phone, string LastOrder)
{
    public override string ToString() => Phone.Length > 0 ? $"{Name}, {Phone}" : Name;
}

/// <summary>Customers of earlier orders, so nobody types an address twice.</summary>
public sealed class CustomerBook(OrderStore orders)
{
    private const int MostShown = 8;

    private IReadOnlyList<KnownCustomer> known = [];

    /// <summary>Reads the order list again. Slow with many orders, so call it away from the window.</summary>
    public void Refresh() => known = orders.List().Orders
        .Where(order => order.CustomerName.Length > 0)
        .GroupBy(order => (order.CustomerName.Trim().ToUpperInvariant(), Digits(order.CustomerPhone)))
        .Select(group => new KnownCustomer(group.First().CustomerName.Trim(), group.First().CustomerPhone,
            group.First().Number))
        .ToList();

    /// <summary>Customers whose name or phone holds what was typed; "chi lan" finds "Chị Lan".</summary>
    public IReadOnlyList<KnownCustomer> Find(string typed)
    {
        if (typed.Trim().Length == 0)
            return known.Take(MostShown).ToList();
        var query = new OrderQuery { Text = typed };
        return known.Where(customer => query.Matches(new OrderSummary
        {
            Number = "",
            CustomerName = customer.Name,
            CustomerPhone = customer.Phone,
        })).Take(MostShown).ToList();
    }

    /// <summary>The whole customer as on their last order, or null when that order cannot be read.</summary>
    public Customer? Recall(KnownCustomer customer)
    {
        try
        {
            return orders.Load(customer.LastOrder).Customer;
        }
        catch (ShopDataException)
        {
            return null;
        }
    }

    private static string Digits(string text) => string.Concat(text.Where(char.IsAsciiDigit));
}
