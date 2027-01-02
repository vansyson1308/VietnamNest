using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Workflows;

/// <summary>One price book as the session works with it.</summary>
internal sealed class PriceState(PriceBook book)
{
    public PriceBook Book { get; } = book;

    /// <summary>
    /// Changes only with what decides the shape of a sign's parts. New prices keep it, so the parts already
    /// worked out stay good; power supplies count with their prices because the cheapest set is chosen.
    /// </summary>
    public string BuildKey { get; } = ContentKey.Of(
        book.Materials.Select(material => material with
        {
            PricePerKgVnd = 0,
            Sizes = [.. material.Sizes.Select(size => size with { PriceVnd = 0 })],
        }),
        book.Returns.Select(sides => sides with
        {
            Heights = [.. sides.Heights.Select(height => height with { PricePerMeterVnd = 0 })],
        }),
        book.LedModules.Select(module => module with { PriceVnd = 0 }),
        book.PowerSupplies);
}
