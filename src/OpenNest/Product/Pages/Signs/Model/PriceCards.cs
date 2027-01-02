#nullable enable
using System.Collections.Generic;
using System.Linq;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages.Signs.Model;

public enum PriceTone
{
    Quiet,
    Good,
    Low,
    Loss,
}

/// <summary>One way of pricing a sign, as shown to the shop.</summary>
public sealed record PriceCard(PriceMethod Method, string Title, string Amount, string Verdict, PriceTone Tone,
    string Explanation, bool IsChosen)
{
    /// <summary>For a narrow screen, where the whole title would be cut off.</summary>
    public string ShortTitle => Method switch
    {
        PriceMethod.SquareMeter => "Theo m²",
        PriceMethod.Centimeter => "Theo cm cao",
        PriceMethod.DevelopedArea => "Mặt và thành",
        PriceMethod.CostPlusMargin when Title.Contains("vốn") => "Vốn cộng lãi",
        _ => Title,
    };
}

/// <summary>A line of the sum at the bottom.</summary>
public sealed record TotalLine(string Name, string Amount);

/// <summary>
/// Words for the money side of the page. With a customer looking on, nothing here tells what the sign
/// costs the shop, or that there is such a thing.
/// </summary>
public static class PriceCards
{
    public static IReadOnlyList<PriceCard> Of(IReadOnlyList<SellingPrice> offers, SellingPrice? chosen,
        bool hidesCost) =>
        offers.Where(offer => !hidesCost || offer.Method != PriceMethod.CostPlusMargin || IsSame(offer, chosen))
            .Select(offer => CardOf(offer, IsSame(offer, chosen), hidesCost)).ToList();

    /// <summary>"Cả đơn lãi 1.200.000 đ (31%)", or empty when it is hidden or there is nothing to say.</summary>
    public static string ProfitOf(Quote quote, bool hidesCost)
    {
        if (hidesCost || quote.Lines.Count == 0)
            return "";
        return quote.ProfitVnd < 0
            ? $"Cả đơn lỗ {VietnameseMoney.Format(-quote.ProfitVnd)}"
            : $"Cả đơn lãi {VietnameseMoney.Format(quote.ProfitVnd)} ({PriceText.Number(quote.Margin * 100, 0)}%)"
                + QuoteBuilder.MissingCostNote(quote);
    }

    public static IReadOnlyList<TotalLine> TotalsOf(Quote quote)
    {
        var lines = new List<TotalLine>();
        if (quote.DiscountVnd > 0 || quote.VatVnd > 0)
            lines.Add(new TotalLine("Cộng", VietnameseMoney.Format(quote.SubtotalVnd)));
        if (quote.DiscountVnd > 0)
        {
            lines.Add(new TotalLine(QuoteBuilder.DiscountName(quote), VietnameseMoney.Format(-quote.DiscountVnd)));
        }
        if (quote.VatVnd > 0 && quote.VatPercent is { } percent)
            lines.Add(new TotalLine($"VAT {percent}%", VietnameseMoney.Format(quote.VatVnd)));
        return lines;
    }

    private static bool IsSame(SellingPrice offer, SellingPrice? chosen) => offer.Method == chosen?.Method;

    private static PriceCard CardOf(SellingPrice offer, bool isChosen, bool hidesCost)
    {
        var copies = offer.Copies > 1 ? $"{offer.Copies} bộ x {VietnameseMoney.Format(offer.UnitVnd)}. " : "";
        if (hidesCost)
        {
            var isFromCost = offer.Method == PriceMethod.CostPlusMargin;
            return new PriceCard(offer.Method, isFromCost ? "Giá đã chọn" : offer.Name,
                VietnameseMoney.Format(offer.AmountVnd), "", PriceTone.Quiet,
                (copies + (isFromCost ? "" : offer.Explanation)).TrimEnd(), isChosen);
        }
        var tone = offer.Verdict switch
        {
            PriceVerdict.Loss => PriceTone.Loss,
            PriceVerdict.BelowTarget => PriceTone.Low,
            _ => offer.CostIsComplete ? PriceTone.Good : PriceTone.Low,
        };
        return new PriceCard(offer.Method, offer.Name, VietnameseMoney.Format(offer.AmountVnd),
            offer.VerdictText + (offer.CostIsComplete ? "" : ", chưa tính đủ vốn"), tone, copies + offer.Explanation,
            isChosen);
    }
}
