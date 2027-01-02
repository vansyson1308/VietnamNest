#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using VietnamNest.Shop.Mockups;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Signs.Model;

/// <summary>Something sold with the signs that is not a sign: installing, a steel frame.</summary>
public sealed record ExtraItem(string Name, long PriceVnd, long CostVnd = 0);

/// <summary>One sign of the order and the price picked for it.</summary>
public sealed record SignItem
{
    /// <summary>Stays the same while the sign is edited, so results find their sign again.</summary>
    public Guid Key { get; init; } = Guid.NewGuid();

    public required SignSpec Spec { get; init; }

    /// <summary>Null until the shop picks one.</summary>
    public PriceMethod? Method { get; init; }

    /// <summary>For one copy, with <see cref="PriceMethod.Own"/>.</summary>
    public long OwnPriceVnd { get; init; }

    /// <summary>The sign on a photo of the customer's house, or null.</summary>
    public SignMockup? Mockup { get; init; }

    /// <summary>What to call it on its tab.</summary>
    public string Title => QuoteBuilder.NameOf(Spec) is { Length: > 0 } name ? name
        : Spec.Artwork is { } artwork ? artwork.FileName : "Biển mới";
}

/// <summary>Everything typed on the sign page. Each edit makes a new one, which is what undo goes back to.</summary>
public sealed record SignInput
{
    public IReadOnlyList<SignItem> Items { get; init; } = [];
    public int Current { get; init; }
    public Customer Customer { get; init; } = new();
    public IReadOnlyList<ExtraItem> Extras { get; init; } = [];
    public double DiscountPercent { get; init; }

    /// <summary>0, 8 or 10; null when the quote does not split tax out.</summary>
    public int? VatPercent { get; init; }

    public string Notes { get; init; } = "";
    public DateOnly? DueOn { get; init; }

    public SignItem Item => Items[System.Math.Clamp(Current, 0, Items.Count - 1)];
    public IReadOnlyList<OrderMockup> Mockups => Items.Select((item, i) => (item.Mockup, Sign: i))
        .Where(item => item.Mockup is not null).Select(item => new OrderMockup(item.Sign, item.Mockup!)).ToList();

    public IReadOnlyList<SignSpec> Specs => Items.Select(item => item.Spec).ToList();

    public SignInput WithItem(SignItem item) =>
        this with { Items = Items.Select(other => other.Key == item.Key ? item : other).ToList() };

    public SignInput WithSpec(Func<SignSpec, SignSpec> change) =>
        WithItem(Item with { Spec = change(Item.Spec) });

    public SignInput WithLine(int index, Func<SignLine, SignLine> change) => WithSpec(spec => spec with
    {
        Lines = spec.Lines.Select((line, i) => i == index ? change(line) : line).ToList(),
    });

    public SignInput Add(SignItem item) => this with { Items = [.. Items, item], Current = Items.Count };

    /// <summary>A copy right after the sign, which is then the one being edited.</summary>
    public SignInput Duplicate()
    {
        var items = Items.ToList();
        items.Insert(Current + 1, Item with { Key = Guid.NewGuid() });
        return this with { Items = items, Current = Current + 1 };
    }

    /// <summary>Takes the sign out; the last one is never taken out.</summary>
    public SignInput Remove(int index)
    {
        if (Items.Count < 2)
            return this;
        var items = Items.Where((_, i) => i != index).ToList();
        var current = index < Current ? Current - 1 : Current;
        return this with { Items = items, Current = System.Math.Min(current, items.Count - 1) };
    }
}
