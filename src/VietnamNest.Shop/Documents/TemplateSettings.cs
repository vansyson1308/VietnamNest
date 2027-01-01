namespace VietnamNest.Shop.Documents;

/// <summary>What the install template is printed on.</summary>
public enum TemplatePaper
{
    /// <summary>A large-format printer: one long page per strip of roll.</summary>
    Roll,

    /// <summary>An office printer: sheets to tape together.</summary>
    A4,

    /// <summary>An A3 office printer: sheets to tape together.</summary>
    A3,
}

/// <summary>How the full-size install template is printed.</summary>
public sealed record TemplateSettings
{
    /// <summary>Roll widths sold in Vietnam, in millimeters.</summary>
    public static IReadOnlyList<double> RollWidths { get; } = [600, 900, 1200, 1500];

    public TemplatePaper Paper { get; init; } = TemplatePaper.Roll;

    /// <summary>Used with <see cref="TemplatePaper.Roll"/> only.</summary>
    public double RollWidthMm { get; init; } = 900;

    /// <summary>How much two neighboring sheets share, to line them up and tape them.</summary>
    public double OverlapMm { get; init; } = 10;

    /// <summary>Marks suggested fixing holes, clear of the LED modules.</summary>
    public bool ShowHoles { get; init; } = true;
}

/// <summary>How many sheets a template takes, to tell the shop before it prints.</summary>
public sealed record TemplateSize(int Columns, int Rows, double SheetWidthMm, double SheetHeightMm)
{
    public int SheetCount => Columns * Rows;
}
