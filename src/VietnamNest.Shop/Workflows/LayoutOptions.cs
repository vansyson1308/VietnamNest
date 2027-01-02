namespace VietnamNest.Shop.Workflows;

/// <summary>What the shop may change before sheets are laid out. Left alone, it is what most shops do.</summary>
public sealed record LayoutOptions
{
    /// <summary>Fills leftovers from the shelf before a new sheet is opened.</summary>
    public bool UseOffcuts { get; init; } = true;

    /// <summary>Longest search for each material; it ends sooner once nothing better turns up.</summary>
    public TimeSpan TimePerMaterial { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>Null for the usual gap of the material and the machine that cuts it.</summary>
    public double? PartGapMm { get; init; }

    /// <summary>Null for the usual margin.</summary>
    public double? EdgeMarginMm { get; init; }

    /// <summary>The one sheet size to use for a material, by its id; others use every size in the price book.</summary>
    public IReadOnlyDictionary<string, (double W, double L)>? SheetSizes { get; init; }

    /// <summary>The order's number, when it has one: leftovers held for it may then be used.</summary>
    public string? OrderNumber { get; init; }
}
