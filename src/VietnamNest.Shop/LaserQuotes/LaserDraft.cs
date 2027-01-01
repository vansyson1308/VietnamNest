using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Importing;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.LaserQuotes;

/// <summary>What the shop changed about how a file is read. Saved, so the file reads the same again.</summary>
public sealed record FileChoices
{
    /// <summary>Times the size the file came in at.</summary>
    public double Scale { get; init; } = 1;
    public int Page { get; init; } = 1;
    public bool RemoveFrame { get; init; }
    public double JoinGapMm { get; init; } = new ImportSettings().JoinGapMm;
    public IReadOnlyDictionary<string, PathUse> Uses { get; init; } = new Dictionary<string, PathUse>();

    public ImportSettings ToSettings() => new()
    {
        Scale = Scale,
        Page = Page,
        RemoveFrame = RemoveFrame,
        JoinGapMm = JoinGapMm,
        Uses = Uses,
    };
}

/// <summary>One kind of piece to cut: one line of the table.</summary>
public sealed record LaserRow
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required Region Shape { get; init; }
    public IReadOnlyList<MarkPath> Marks { get; init; } = [];

    /// <summary>One of <see cref="MaterialChoices.Kinds"/>, known before the thickness is.</summary>
    public string? Kind { get; init; }
    public double? ThicknessMm { get; init; }

    /// <summary>Null until both the kind and a thickness the price book has are chosen.</summary>
    public string? MaterialId { get; init; }
    public int Quantity { get; init; } = 1;

    /// <summary>How many of it one drawing holds.</summary>
    public int PerDrawing { get; init; } = 1;

    /// <summary>Read from the file name and not yet confirmed.</summary>
    public bool MaterialIsGuess { get; init; }

    /// <summary>Read from the file name and not yet confirmed.</summary>
    public bool QuantityIsGuess { get; init; }

    public bool HasGuess => MaterialIsGuess || QuantityIsGuess;
}

/// <summary>A file the customer sent and the pieces found in it.</summary>
public sealed record LaserFile
{
    public required string Id { get; init; }
    public required string Name { get; init; }

    /// <summary>Null for an order opened again: only its clean shapes were kept.</summary>
    public string? Path { get; init; }
    public FileChoices Choices { get; init; } = new();

    /// <summary>True until <see cref="LaserDesk.Fill"/> brings its pieces.</summary>
    public bool IsReading { get; init; }

    public IReadOnlyList<LaserRow> Rows { get; init; } = [];

    /// <summary>Why it could not be used, or empty.</summary>
    public string Fault { get; init; } = "";

    /// <summary>What still needs a look, worst first.</summary>
    public IReadOnlyList<Notice> Doubts { get; init; } = [];

    /// <summary>Why the size looks wrong, or empty. A wrong size makes every price wrong.</summary>
    public string SizeDoubt { get; init; } = "";

    /// <summary>What the file name asked for that the price book lacks.</summary>
    public string MissingMaterial { get; init; } = "";
}

/// <summary>Everything typed on the laser page. Immutable, so undo and autosave need no care.</summary>
public sealed record LaserDraft
{
    public int Version { get; init; } = 1;
    public IReadOnlyList<LaserFile> Files { get; init; } = [];
    public Customer Customer { get; init; } = new();
    public DateOnly? DueOn { get; init; }
    public string Notes { get; init; } = "";
    public SheetCharge SheetCharge { get; init; }
    public bool Rush { get; init; }

    /// <summary>Null takes the price book's own tier.</summary>
    public double? DiscountPercent { get; init; }

    /// <summary>Lines typed by hand: bending, painting, delivery.</summary>
    public IReadOnlyList<QuoteLine> Extras { get; init; } = [];

    /// <summary>The one sheet size to lay a material on, by its id; others use every size in the price book.</summary>
    public IReadOnlyDictionary<string, SheetSize> SheetSizes { get; init; } = new Dictionary<string, SheetSize>();

    /// <summary>The saved order this draft changes, or null for a new one.</summary>
    public string? OrderNumber { get; init; }

    public IEnumerable<LaserRow> Rows => Files.SelectMany(file => file.Rows);
    public bool IsEmpty => Files.Count == 0 && Extras.Count == 0 && Customer == new Customer() && Notes.Length == 0;

    /// <summary>The rows that are ready to price and cut, as a job.</summary>
    public LaserJob ToJob() => new()
    {
        Items = Files.SelectMany(file => file.Rows
            .Where(row => row.MaterialId is not null)
            .Select(row => new LaserItem
            {
                Name = row.Name,
                Shape = row.Shape,
                Marks = row.Marks,
                MaterialId = row.MaterialId!,
                Quantity = row.Quantity,
                SourceFile = file.Name,
            })).ToList(),
        SheetCharge = SheetCharge,
        Rush = Rush,
        DiscountPercent = DiscountPercent,
        Extras = Extras,
    };

    /// <summary>An order opened again, with exactly the shapes and numbers it was saved with.</summary>
    public static LaserDraft Of(Order order, MaterialChoices choices)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(choices);
        var job = order.Laser ?? new LaserJob();
        return new LaserDraft
        {
            Files = job.Items.GroupBy(item => item.SourceFile ?? item.Name).Select(group => new LaserFile
            {
                Id = LaserDesk.NewId(),
                Name = group.Key,
                Rows = group.Select(item => ToRow(item, choices)).ToList(),
            }).ToList(),
            Customer = order.Customer,
            DueOn = order.DueOn,
            Notes = order.Notes,
            SheetCharge = job.SheetCharge,
            Rush = job.Rush,
            DiscountPercent = job.DiscountPercent,
            Extras = job.Extras,
            OrderNumber = order.Number,
        };
    }

    private static LaserRow ToRow(LaserItem item, MaterialChoices choices)
    {
        var kind = choices.KindOf(item.MaterialId);
        return new LaserRow
        {
            Id = LaserDesk.NewId(),
            Name = item.Name,
            Shape = item.Shape,
            Marks = item.Marks,
            MaterialId = item.MaterialId,
            Kind = kind,
            ThicknessMm = choices.Of(kind).FirstOrDefault(sheet => sheet.Id == item.MaterialId)?.ThicknessMm,
            Quantity = item.Quantity,
        };
    }
}
