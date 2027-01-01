namespace VietnamNest.Shop.Documents;

/// <summary>
/// How a full-size drawing is divided over sheets. Every sheet has a margin, a window on the drawing and a
/// strip of notes under the window. Neighboring windows overlap.
/// </summary>
internal sealed record TemplateTiling
{
    /// <summary>A PDF page may not be longer than 5080 mm; viewers and print shops choke beyond it.</summary>
    public const double LongestSheetMm = 5000;

    /// <summary>White paper kept round the drawing, so that no line lies on the edge of a window.</summary>
    private const double PaddingMm = 5;

    // The notes need this much even under a short sign.
    private const double ShortestWindowMm = 250;
    private const double LeastOverlapMm = 10;
    private const double MostOverlapMm = 50;
    private const double RollMargin = 10;
    private const double RollStrip = 26;
    private const double SheetMargin = 7;
    private const double SheetStrip = 13;

    public required double SheetWidth { get; init; }
    public required double SheetHeight { get; init; }
    public required double Margin { get; init; }
    public required double StripHeight { get; init; }
    public required double Overlap { get; init; }
    public required int Columns { get; init; }
    public required int Rows { get; init; }

    /// <summary>The top left corner of the first window, in sign coordinates.</summary>
    public required double StartX { get; init; }
    public required double StartY { get; init; }

    public int Count => Columns * Rows;
    public double WindowWidth => SheetWidth - 2 * Margin;
    public double WindowHeight => SheetHeight - 2 * Margin - StripHeight;
    private double StepX => WindowWidth - Overlap;
    private double StepY => WindowHeight - Overlap;

    /// <summary>The window on its sheet.</summary>
    public Box Window => new(Margin, Margin, WindowWidth, WindowHeight);

    /// <summary>The strip of notes on its sheet.</summary>
    public Box Strip => new(Margin, Margin + WindowHeight, WindowWidth, StripHeight);

    /// <summary>What one window shows, in sign coordinates. Row 0 is the top one.</summary>
    public Bounds Shown(int column, int row)
    {
        var (left, top) = (StartX + column * StepX, StartY - row * StepY);
        return new Bounds(left, top - WindowHeight, left + WindowWidth, top);
    }

    /// <summary>Full size: one millimeter on the sign is one on the paper.</summary>
    public Placement At(int column, int row)
    {
        var shown = Shown(column, row);
        return new Placement(1, Margin - shown.MinX, Margin + shown.MaxY);
    }

    public static TemplateTiling For(Bounds drawing, TemplateSettings settings)
    {
        var area = drawing.Grow(PaddingMm);
        var overlap = double.IsFinite(settings.OverlapMm)
            ? Math.Clamp(settings.OverlapMm, LeastOverlapMm, MostOverlapMm)
            : LeastOverlapMm;
        return settings.Paper switch
        {
            TemplatePaper.A4 => OnSheets(area, 210, 297, overlap),
            TemplatePaper.A3 => OnSheets(area, 297, 420, overlap),
            _ => OnRoll(area, settings.RollWidthMm, overlap),
        };
    }

    private static TemplateTiling OnSheets(Bounds area, double shortSide, double longSide, double overlap)
    {
        var wide = Cover(area, longSide, shortSide, SheetMargin, SheetStrip, overlap);
        var tall = Cover(area, shortSide, longSide, SheetMargin, SheetStrip, overlap);
        return tall.Count < wide.Count ? tall : wide;
    }

    /// <summary>The sign runs along the roll or across it: first the fewest joins, then the least paper.</summary>
    private static TemplateTiling OnRoll(Bounds area, double rollWidth, double overlap)
    {
        var narrowest = ShortestWindowMm + 2 * RollMargin;
        if (!(rollWidth >= narrowest && rollWidth <= LongestSheetMm))
        {
            throw new ArgumentException(
                $"Khổ cuộn phải từ {narrowest} tới {LongestSheetMm} mm. Chọn lại khổ cuộn.");
        }
        var along = Cover(area, LengthFor(area.Width, 2 * RollMargin, overlap), rollWidth, RollMargin, RollStrip,
            overlap);
        var across = Cover(area, rollWidth, LengthFor(area.Height, 2 * RollMargin + RollStrip, overlap), RollMargin,
            RollStrip, overlap);
        if (across.Count != along.Count)
            return across.Count < along.Count ? across : along;
        return across.SheetHeight < along.SheetWidth ? across : along;
    }

    /// <summary>The shortest equal sheets that cover a length without passing the longest one allowed.</summary>
    private static double LengthFor(double length, double unprinted, double overlap)
    {
        var count = CountFor(length, LongestSheetMm - unprinted, overlap);
        var window = (length + (count - 1) * overlap) / count;
        return Math.Max(window, ShortestWindowMm) + unprinted;
    }

    private static TemplateTiling Cover(Bounds area, double width, double height, double margin, double strip,
        double overlap)
    {
        var (windowWidth, windowHeight) = (width - 2 * margin, height - 2 * margin - strip);
        var columns = CountFor(area.Width, windowWidth, overlap);
        var rows = CountFor(area.Height, windowHeight, overlap);
        var (spareX, spareY) = (Covered(columns, windowWidth) - area.Width, Covered(rows, windowHeight) - area.Height);
        return new TemplateTiling
        {
            SheetWidth = width,
            SheetHeight = height,
            Margin = margin,
            StripHeight = strip,
            Overlap = overlap,
            Columns = columns,
            Rows = rows,
            StartX = area.MinX - spareX / 2,
            StartY = area.MaxY + spareY / 2,
        };

        double Covered(int count, double window) => count * window - (count - 1) * overlap;
    }

    // A hair of tolerance, so that a length made to fit exactly is not given one more sheet.
    private static int CountFor(double length, double window, double overlap) => length <= window + 1e-6
        ? 1
        : (int)Math.Ceiling((length - overlap) / (window - overlap) - 1e-6);
}
