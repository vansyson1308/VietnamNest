namespace VietnamNest.Shop.Pricing;

/// <summary>What a sheet is made of, which decides how it is cut and priced.</summary>
public enum MaterialFamily
{
    Acrylic,
    AcrylicMirror,
    Formex,
    AluComposite,
    Stainless,
    StainlessMirror,
    Steel,
    Galvanized,
    Aluminium,
    Wood,
    Other,
}

/// <summary>One sheet size a supplier sells and its price.</summary>
public sealed record SheetSize(double WidthMm, double LengthMm, long PriceVnd);

/// <summary>A sheet material in one thickness and color. Thicknesses such as 2.8 are real goods: never round them.</summary>
public sealed record SheetMaterial
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required MaterialFamily Family { get; init; }
    public required double ThicknessMm { get; init; }
    public string Color { get; init; } = "";

    /// <summary>Grams per cubic centimeter.</summary>
    public double Density { get; init; }

    public IReadOnlyList<SheetSize> Sizes { get; init; } = [];

    /// <summary>Used when a size has no price of its own: metal is bought by weight.</summary>
    public long PricePerKgVnd { get; init; }

    /// <summary>False for brushed, mirror film with an arrow, or printed sheets.</summary>
    public bool PartsMayTurn { get; init; } = true;

    public double WeightKg(double areaMm2) => areaMm2 * ThicknessMm * Density / 1e6;

    /// <summary>The price of one full sheet: the supplier's own, else by weight.</summary>
    public long PriceOf(SheetSize size) => size.PriceVnd > 0
        ? size.PriceVnd
        : (long)Math.Round(WeightKg(size.WidthMm * size.LengthMm) * PricePerKgVnd);
}

/// <summary>Strip for the sides of raised letters, sold by the meter in fixed heights.</summary>
public sealed record ReturnMaterial
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public double ThicknessMm { get; init; }

    /// <summary>Strip height in millimeters to price per meter. Empty when cut from <see cref="SheetMaterialId"/>.</summary>
    public IReadOnlyList<ReturnHeight> Heights { get; init; } = [];

    /// <summary>The sheet the strips are cut from, when they are not bought as coil.</summary>
    public string? SheetMaterialId { get; init; }
}

public sealed record ReturnHeight(double HeightMm, long PricePerMeterVnd);

public sealed record LedModule
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required double LengthMm { get; init; }
    public required double WidthMm { get; init; }
    public required double Watts { get; init; }

    /// <summary>Most modules on one run before the far end dims.</summary>
    public int MaxPerRun { get; init; } = 25;

    public long PriceVnd { get; init; }
}

public sealed record PowerSupply
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required double RatedWatts { get; init; }

    /// <summary>What the shop allows it to carry day after day; below the rated power.</summary>
    public required double UsableWatts { get; init; }

    public long PriceVnd { get; init; }
}

/// <summary>What a labor or service price is charged by.</summary>
public enum RateUnit
{
    PerLetter,
    PerMeterOfCut,
    PerMeterOfReturn,
    PerSquareMeter,
    PerLedModule,
    PerSign,
    PerHour,

    /// <summary>Once for a cutting job, however small: taking in the files, loading the sheet, sorting.</summary>
    PerCuttingJob,

    /// <summary>Once for a sign, however many copies are made of it: drawing it up, the files.</summary>
    PerDesign,

    /// <summary>The background panel with its frame, or the panel the letters are cut out of.</summary>
    PerPanelSquareMeter,
}

/// <summary>What one step costs the shop.</summary>
public sealed record WorkRate(string Id, string Name, RateUnit Unit, long CostVnd)
{
    /// <summary>The kinds of sign that need this step; empty for every kind.</summary>
    public IReadOnlyList<string> Constructions { get; init; } = [];

    /// <summary>The materials this step is for, such as those one machine cuts; empty for every material.</summary>
    public IReadOnlyList<MaterialFamily> Families { get; init; } = [];

    public bool IsFor(MaterialFamily family) => Families.Count == 0 || Families.Contains(family);

    public bool IsFor(string constructionId) => Constructions.Count == 0 || Constructions.Contains(constructionId);
}

/// <summary>What the shop charges for letters whose height is in [FromMm, ToMm).</summary>
public sealed record LetterTier(double FromMm, double ToMm, long PriceVnd);

/// <summary>The shop's selling prices for one kind of sign, for one group of customers.</summary>
public sealed record SignPrices
{
    public required string ConstructionId { get; init; }

    /// <summary>Per square meter of the lettering's bounding box. Zero when the shop does not sell this way.</summary>
    public long PerSquareMeterVnd { get; init; }

    /// <summary>Per centimeter of height per letter. Zero when the shop does not sell this way.</summary>
    public long PerCentimeterVnd { get; init; }

    /// <summary>
    /// Per square meter of face plus sides, LEDs and power charged on top: how very large letters are sold.
    /// Zero when the shop does not sell this way.
    /// </summary>
    public long PerDevelopedSquareMeterVnd { get; init; }

    public IReadOnlyList<LetterTier> PerLetter { get; init; } = [];

    /// <summary>True when <see cref="PerLetter"/> leaves out the power supplies, which are then added.</summary>
    public bool LettersExcludePower { get; init; }
}

public enum CustomerKind
{
    /// <summary>The end customer.</summary>
    Retail,

    /// <summary>Another shop or an installer ("giá thợ").</summary>
    Trade,
}

/// <summary>Cutting price and speed for one family at one thickness.</summary>
public sealed record CutRate
{
    public required MaterialFamily Family { get; init; }
    public required double ThicknessMm { get; init; }

    /// <summary>Selling price per meter of cut.</summary>
    public long PerMeterVnd { get; init; }

    /// <summary>Selling price per pierce.</summary>
    public long PerPierceVnd { get; init; }

    /// <summary>Steady cutting speed, for the time estimate.</summary>
    public double MetersPerMinute { get; init; }

    public double PierceSeconds { get; init; }
}

/// <summary>A discount for orders from an amount up.</summary>
public sealed record DiscountTier(long FromVnd, double Percent);

public enum SheetCharge
{
    /// <summary>The customer pays for every sheet opened.</summary>
    WholeSheets,

    /// <summary>The customer pays for the part area plus the waste percentage.</summary>
    UsedArea,

    /// <summary>The customer brings the sheet.</summary>
    CustomerSupplied,
}

/// <summary>
/// Everything the shop prices by. Ships filled with sample prices so the screens are not empty;
/// <see cref="IsSample"/> stays true, and every quote says so, until the shop saves its own.
/// </summary>
public sealed record PriceBook
{
    public int Version { get; init; } = 1;
    public bool IsSample { get; init; } = true;
    public DateOnly UpdatedOn { get; init; }
    public IReadOnlyList<SheetMaterial> Materials { get; init; } = [];
    public IReadOnlyList<ReturnMaterial> Returns { get; init; } = [];
    public IReadOnlyList<LedModule> LedModules { get; init; } = [];
    public IReadOnlyList<PowerSupply> PowerSupplies { get; init; } = [];

    /// <summary>What work costs the shop, for the cost side of a sign.</summary>
    public IReadOnlyList<WorkRate> Work { get; init; } = [];

    public IReadOnlyList<SignPrices> RetailSigns { get; init; } = [];
    public IReadOnlyList<SignPrices> TradeSigns { get; init; } = [];

    /// <summary>A background panel with its frame, per square meter, for end customers. Zero when not priced.</summary>
    public long RetailPanelPerSquareMeterVnd { get; init; }

    /// <summary>The same panel for other shops.</summary>
    public long TradePanelPerSquareMeterVnd { get; init; }

    public IReadOnlyList<CutRate> CutRates { get; init; } = [];

    /// <summary>Real machine time over steady cutting time: rapids, corners and slow starts.</summary>
    public double MachineTimeFactor { get; init; } = 1.3;
    public IReadOnlyList<DiscountTier> Discounts { get; init; } = [];

    /// <summary>The least a job costs, whatever its size.</summary>
    public long MinimumJobVnd { get; init; }

    public double RushPercent { get; init; }

    /// <summary>Added to used area when the customer pays for <see cref="SheetCharge.UsedArea"/>.</summary>
    public double WastePercent { get; init; }

    /// <summary>Added to the price of sheets sold with a cutting job.</summary>
    public double MaterialMarkupPercent { get; init; }

    /// <summary>Selling prices of signs are rounded to this many dong.</summary>
    public long RoundToVnd { get; init; } = 1000;

    /// <summary>
    /// Rent, power and wear, as a share of labor and machine time. Sheets and lamps are only passed on, so
    /// they carry none of it.
    /// </summary>
    public double OverheadPercent { get; init; }

    /// <summary>The margin the shop wants, as a share of the selling price.</summary>
    public double TargetMarginPercent { get; init; }

    /// <summary>0, 8 or 10; null when the quote does not split tax out.</summary>
    public int? VatPercent { get; init; }

    public SheetMaterial? Material(string id) => Materials.FirstOrDefault(material => material.Id == id);
}
