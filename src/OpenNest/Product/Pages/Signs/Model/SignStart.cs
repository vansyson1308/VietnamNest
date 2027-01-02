#nullable enable
using System.Collections.Generic;
using System.Linq;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Signs.Model;

/// <summary>What the page starts from: an empty sign, or an order saved earlier.</summary>
public static class SignStart
{
    public static SignInput Empty(SignPreferences preferences, FontChoice? font, PriceBook prices) => new()
    {
        Items = [NewItem(preferences, font, prices)],
        VatPercent = prices.VatPercent,
    };

    public static SignItem NewItem(SignPreferences preferences, FontChoice? font, PriceBook prices)
    {
        var constructions = SignConstructions.Defaults(prices);
        var construction = constructions.FirstOrDefault(kind => kind.Id == preferences.ConstructionId)
            ?? constructions[0];
        var front = prices.Material(MaterialChoices.FrontOf(construction)?.MaterialId ?? "");
        return new SignItem
        {
            Spec = new SignSpec
            {
                Construction = construction,
                FaceColor = MaterialChoices.ColorFor(front, ""),
                Lines = [new SignLine { Font = font, CapHeightMm = preferences.CapHeightMm }],
            },
            Method = preferences.Method,
        };
    }

    /// <summary>A saved order as it was typed. Its prices come back as agreed, whatever the list says now.</summary>
    public static SignInput From(Order order)
    {
        var agreed = order.Quote.Lines.TakeWhile(line => line.Unit == QuoteBuilder.SignUnit).ToList();
        // A sign that could not be priced has no line, and then nobody can tell which line is whose.
        var isPriced = agreed.Count == order.Signs.Count;
        return new SignInput
        {
            Items = order.Signs.Select((spec, i) => isPriced
                ? new SignItem { Spec = spec, Method = PriceMethod.Own, OwnPriceVnd = agreed[i].UnitPriceVnd }
                : new SignItem { Spec = spec }).Select((item, i) => item with
                {
                    Mockup = order.Mockups.FirstOrDefault(shown => shown.Sign == i)?.Mockup,
                }).ToList(),
            Extras = order.Quote.Lines.Skip(agreed.Count).Where(line => !QuoteBuilder.IsMinimumTopUp(line))
                .Select(line => new ExtraItem(line.Description, line.AmountVnd, line.CostVnd)).ToList(),
            Customer = order.Customer,
            DiscountPercent = order.Quote.DiscountPercent,
            VatPercent = order.Quote.VatPercent,
            Notes = order.Notes,
            DueOn = order.DueOn,
        };
    }

    /// <summary>The offer a sign's own price is the same as, so a reopened order shows the way it was picked.</summary>
    public static SellingPrice? SameAsOwn(SignItem item, IReadOnlyList<SellingPrice> offers) =>
        item.Method == PriceMethod.Own ? offers.FirstOrDefault(offer => offer.UnitVnd == item.OwnPriceVnd) : null;
}
