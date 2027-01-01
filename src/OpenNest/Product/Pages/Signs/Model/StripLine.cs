#nullable enable
using System.Collections.Generic;
using System.Linq;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Signs.Model;

/// <summary>One kind of side, with how many the sign needs.</summary>
public sealed record StripLine(ReturnStrip Strip, int Count, bool IsPicked)
{
    private const double SameMm = 0.5;

    public string Name => Count > 1 ? $"{Strip.Name} ({Count} cái)" : Strip.Name;

    public string Size => $"{PriceText.Number(Strip.LengthMm, 0)} x {PriceText.Number(Strip.HeightMm, 0)} mm"
        + (Strip.Bends.Count > 0 ? $", {Strip.Bends.Count} chỗ gấp" : "");

    /// <summary>Equal sides of equal letters in one line, in the order of the letters.</summary>
    public static IReadOnlyList<StripLine> Of(IReadOnlyList<ReturnStrip> strips, int? glyph) => strips
        .GroupBy(strip => (strip.Name, System.Math.Round(strip.LengthMm / SameMm)))
        .Select(group => new StripLine(group.First(), group.Count(), group.Any(strip => strip.Glyph == glyph)))
        .ToList();
}
