namespace OpenNest.Reporting;

/// <summary>A label's rectangle on its sheet, in inches from the page's top-left corner.</summary>
public readonly record struct LabelCell(double Left, double Top, double Width, double Height)
{
    public double Right => Left + Width;
    public double Bottom => Top + Height;
}

/// <summary>
/// A sheet of stick-on labels, by geometry rather than brand: anything printed for one layout
/// prints on every sheet cut the same way (Avery 5160 and its weatherproof twin 5520). Every
/// length is in inches; labels fill left to right, then down.
/// </summary>
/// <param name="Id">Stable key the desktop remembers and MCP accepts ("5160").</param>
/// <param name="Name">What the dialog lists.</param>
/// <param name="HorizontalPitch">From one column's left edge to the next column's.</param>
/// <param name="VerticalPitch">From one row's top edge to the next row's.</param>
public sealed record LabelSheetLayout(string Id, string Name, double PageWidth, double PageHeight,
    double TopMargin, double LeftMargin, int Columns, int Rows, double LabelWidth, double LabelHeight,
    double HorizontalPitch, double VerticalPitch, double CornerRadius)
{
    /// <summary>Avery 5160 / 5520 address labels: 1" x 2-5/8", 3 across and 10 down on Letter.</summary>
    public static LabelSheetLayout Avery5160 { get; } = new("5160", "Avery 5160 / 5520 (1\" x 2-5/8\", 30 per sheet)",
        8.5, 11, 0.5, 0.1875, 3, 10, 2.625, 1, 2.75, 1, 0.0625);

    /// <summary>Avery 5163 shipping labels: 2" x 4", 2 across and 5 down on Letter. Room for a plate picture.</summary>
    public static LabelSheetLayout Avery5163 { get; } = new("5163", "Avery 5163 (2\" x 4\", 10 per sheet)",
        8.5, 11, 0.5, 0.15625, 2, 5, 4, 2, 4.1875, 2, 0.125);

    /// <summary>63.5 x 38.1 mm labels, 3 across and 7 down on A4, as Avery L7160 and sheets cut like it.</summary>
    public static LabelSheetLayout A4Of21 { get; } = new("L7160", "A4, 21 labels of 63.5 x 38.1 mm (Avery L7160)",
        8.2677, 11.6929, 0.5965, 0.2839, 3, 7, 2.5, 1.5, 2.6, 1.5, 0.1);

    /// <summary>The built-in layouts, the default first. Adding a template is one entry here.</summary>
    public static IReadOnlyList<LabelSheetLayout> BuiltIn { get; } = [Avery5160, Avery5163, A4Of21];

    /// <summary>The layout to start with: A4 in Vietnam, where shops have no Letter paper.</summary>
    public static LabelSheetLayout Default => Tr.Language == "vi" ? A4Of21 : Avery5160;

    /// <summary>The built-in layout with this id (case ignored), or null.</summary>
    public static LabelSheetLayout? Find(string? id) =>
        BuiltIn.FirstOrDefault(layout => string.Equals(layout.Id, id?.Trim(), StringComparison.OrdinalIgnoreCase));

    public int LabelsPerSheet => Columns * Rows;

    /// <summary>Labels this large have room for a plate thumbnail beside the text.</summary>
    public bool HasThumbnail => LabelHeight >= 1.5 && LabelWidth >= 3;

    /// <summary>The label in <paramref name="row"/> and <paramref name="column"/>, both counted from 0.</summary>
    public LabelCell Cell(int row, int column)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, Rows);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, Columns);
        return new LabelCell(LeftMargin + column * HorizontalPitch, TopMargin + row * VerticalPitch, LabelWidth, LabelHeight);
    }

    /// <summary>The label at a sheet position counted from 0, left to right then down.</summary>
    public LabelCell Cell(int position) => Cell(position / Columns, position % Columns);
}
