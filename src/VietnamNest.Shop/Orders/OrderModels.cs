using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Mockups;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Orders;

/// <summary>Printed at the top of every quote and ticket.</summary>
public sealed record ShopProfile
{
    public string Name { get; init; } = "";
    public string Address { get; init; } = "";
    public string Phone { get; init; } = "";
    public string Email { get; init; } = "";
    public string TaxCode { get; init; } = "";

    /// <summary>Free text for paying, such as the bank and account the shop wants shown.</summary>
    public string PaymentNote { get; init; } = "";

    public string? LogoPath { get; init; }

    /// <summary>Printed under the total: validity, deposit, delivery.</summary>
    public string QuoteTerms { get; init; } = "";
}

public sealed record Customer
{
    public string Name { get; init; } = "";
    public string Phone { get; init; } = "";
    public string Address { get; init; } = "";
    public string TaxCode { get; init; } = "";
    public CustomerKind Kind { get; init; }
}

public enum OrderStatus
{
    /// <summary>Priced, waiting for the customer.</summary>
    Quoted,
    Accepted,
    InProduction,
    Cut,
    Delivered,
    Cancelled,
}

/// <summary>One priced line of a quote. Amount is Quantity × UnitPriceVnd, rounded to the dong.</summary>
public sealed record QuoteLine
{
    public required string Description { get; init; }
    public string Unit { get; init; } = "";
    public double Quantity { get; init; } = 1;
    public long UnitPriceVnd { get; init; }

    /// <summary>What it costs the shop; zero when not known.</summary>
    public long CostVnd { get; init; }

    public long AmountVnd => (long)Math.Round((decimal)Quantity * UnitPriceVnd, MidpointRounding.AwayFromZero);
}

public sealed record Quote
{
    public IReadOnlyList<QuoteLine> Lines { get; init; } = [];
    public double DiscountPercent { get; init; }

    /// <summary>What the discount is taken from; null for the whole subtotal.</summary>
    public long? DiscountedVnd { get; init; }

    /// <summary>0, 8 or 10; null when tax is not split out.</summary>
    public int? VatPercent { get; init; }

    public long SubtotalVnd => Lines.Sum(line => line.AmountVnd);
    public long DiscountVnd => Share(DiscountedVnd ?? SubtotalVnd, DiscountPercent);
    public long BeforeTaxVnd => SubtotalVnd - DiscountVnd;
    public long VatVnd => VatPercent is { } percent ? Share(BeforeTaxVnd, percent) : 0;
    public long TotalVnd => BeforeTaxVnd + VatVnd;
    public long CostVnd => Lines.Sum(line => line.CostVnd);
    public long ProfitVnd => BeforeTaxVnd - CostVnd;

    /// <summary>Profit as a share of the price before tax, 0 to 1.</summary>
    public double Margin => BeforeTaxVnd == 0 ? 0 : (double)ProfitVnd / BeforeTaxVnd;

    private static long Share(long amount, double percent) =>
        (long)Math.Round(amount * (decimal)percent / 100, MidpointRounding.AwayFromZero);
}

/// <summary>One drawing in a laser cutting order.</summary>
public sealed record LaserItem
{
    public required string Name { get; init; }
    public required Region Shape { get; init; }
    public IReadOnlyList<MarkPath> Marks { get; init; } = [];
    public required string MaterialId { get; init; }
    public int Quantity { get; init; } = 1;
    public string? SourceFile { get; init; }
}

public sealed record LaserJob
{
    public IReadOnlyList<LaserItem> Items { get; init; } = [];
    public SheetCharge SheetCharge { get; init; }
    public bool Rush { get; init; }

    /// <summary>The discount the shop typed; null takes the price book's own tier.</summary>
    public double? DiscountPercent { get; init; }

    /// <summary>Lines typed by hand: bending, painting, delivery. They are in the quote already.</summary>
    public IReadOnlyList<QuoteLine> Extras { get; init; } = [];
}

/// <summary>
/// One order as saved. It holds the inputs, the prices agreed and the sheets cut, never a pointer to a
/// price book that may change later.
/// </summary>
public sealed record Order
{
    public int Version { get; init; } = 1;
    public required string Id { get; init; }

    /// <summary>"BG-2701-003": what the customer reads out on the phone.</summary>
    public required string Number { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime ChangedAt { get; init; }
    public OrderStatus Status { get; init; }
    public Customer Customer { get; init; } = new();
    public string Notes { get; init; } = "";
    public DateOnly? DueOn { get; init; }
    public IReadOnlyList<SignSpec> Signs { get; init; } = [];

    /// <summary>The signs shown on photos of the customer's house; the photos are files of their own.</summary>
    public IReadOnlyList<OrderMockup> Mockups { get; init; } = [];

    public LaserJob? Laser { get; init; }
    public Quote Quote { get; init; } = new();

    /// <summary>True when any price came from the sample price book.</summary>
    public bool UsesSamplePrices { get; init; }

    /// <summary>The layout that was sent to the machine; empty before that.</summary>
    public IReadOnlyList<CutPlan> CutPlans { get; init; } = [];
}

/// <summary>A leftover piece on the shelf.</summary>
public sealed record Offcut
{
    public required string Id { get; init; }

    /// <summary>Written on the piece: "T-012".</summary>
    public required string Code { get; init; }
    public required string MaterialId { get; init; }

    /// <summary>As <see cref="CutPart.Color"/>; empty for a piece nobody gave a color.</summary>
    public string Color { get; init; } = "";

    /// <summary>Its true outline, bounds starting at (0, 0).</summary>
    public required Region Shape { get; init; }
    public DateTime CreatedAt { get; init; }

    /// <summary>The order it was left over from.</summary>
    public string? FromOrder { get; init; }
    public string Shelf { get; init; } = "";

    /// <summary>The order that holds it, so two orders never plan on the same piece.</summary>
    public string? ReservedBy { get; init; }
    public DateTime? UsedAt { get; init; }
}
