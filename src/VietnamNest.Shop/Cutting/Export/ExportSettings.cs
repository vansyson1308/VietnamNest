using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Cutting.Export;

/// <summary>Where the router's Z0 is. The worker sets it by hand, so there is no default.</summary>
public enum RouterZero
{
    /// <summary>Z0 is the top of the sheet.</summary>
    SheetTop,

    /// <summary>Z0 is the table the sheet lies on.</summary>
    TableTop,
}

/// <summary>What happens to marks when a router cuts the sheet.</summary>
public enum RouterMarks
{
    /// <summary>Scratched with the same bit before anything is cut.</summary>
    SameFile,

    /// <summary>In a file of their own, for a V bit.</summary>
    OwnFile,

    Skip,
}

/// <summary>One bit's work on one thickness. Speeds are starting points: try them on a scrap piece first.</summary>
public sealed record RouterSettings
{
    public required RouterZero Zero { get; init; }
    public required double ThicknessMm { get; init; }
    public double ToolDiameterMm { get; init; } = 3.175;

    /// <summary>How far the bit goes past the sheet into the spoil board.</summary>
    public double ThroughMm { get; init; } = 0.3;

    public double DepthPerPassMm { get; init; } = 1;
    public double FeedMmPerMinute { get; init; } = 1200;
    public double PlungeMmPerMinute { get; init; } = 400;
    public int SpindleRpm { get; init; } = 18000;

    /// <summary>Height above the sheet for moving without cutting.</summary>
    public double SafeHeightMm { get; init; } = 10;

    /// <summary>Length along the path the bit takes to reach each pass, so it never drills straight down.</summary>
    public double RampMm { get; init; } = 10;

    /// <summary>Bridges that hold a piece to the sheet, for each outer edge. Zero cuts pieces free.</summary>
    public int TabsPerPart { get; init; }

    public double TabWidthMm { get; init; } = 4;
    public double TabHeightMm { get; init; } = 0.8;

    public RouterMarks Marks { get; init; }
    public double MarkDepthMm { get; init; } = 0.3;

    /// <summary>The table's reach. Left out, the sheet's own size is the limit.</summary>
    public double? TableXMm { get; init; }
    public double? TableYMm { get; init; }

    /// <summary>True runs the bit so its edge climbs into the material; false is conventional milling.</summary>
    public bool Climb { get; init; } = true;

    internal int PassCount => (int)Math.Ceiling((ThicknessMm + ThroughMm) / DepthPerPassMm - 1e-9);

    /// <summary>What must be put right before any program can be written.</summary>
    internal IEnumerable<Notice> Problems()
    {
        if (!(ToolDiameterMm > 0) || !(ThicknessMm > 0) || !(DepthPerPassMm > 0))
            yield return Problem("Đường kính dao, độ dày tấm và chiều sâu mỗi lớp phải lớn hơn 0.");
        if (!(FeedMmPerMinute > 0) || !(PlungeMmPerMinute > 0) || SpindleRpm <= 0)
            yield return Problem("Tốc độ cắt, tốc độ xuống dao và vòng quay phải lớn hơn 0.");
        if (!(SafeHeightMm >= 1))
            yield return Problem("Chiều cao nhấc dao phải từ 1 mm trở lên.");
        if (!(ThroughMm >= 0) || !(RampMm >= 0) || TabsPerPart < 0)
            yield return Problem("Độ cắt quá đáy, đoạn xuống dao và số cầu nối không được âm.");
        if (TabsPerPart > 0 && !(TabWidthMm > 0 && TabHeightMm > 0 && TabHeightMm < ThicknessMm))
            yield return Problem("Cầu nối phải rộng hơn 0 và thấp hơn độ dày tấm.");
        if (Marks != RouterMarks.Skip && !(MarkDepthMm > 0 && MarkDepthMm < ThicknessMm))
            yield return Problem("Độ sâu khắc phải lớn hơn 0 và nhỏ hơn độ dày tấm.");
    }

    private static Notice Problem(string text) => new(NoticeLevel.Problem, text);
}

/// <summary>How files are named and what goes in them.</summary>
public sealed record ExportSettings
{
    /// <summary>
    /// Starts every file name. Kept to four plain letters and digits, since RDWorks stores eight
    /// characters and NcStudio refuses accents.
    /// </summary>
    public string FileCode { get; init; } = "";

    /// <summary>Replaces files of the same name; otherwise nothing is written when one exists.</summary>
    public bool Overwrite { get; init; }

    /// <summary>
    /// Turns sheets a quarter so their long side runs along Y, as most 1325 tables are laid out
    /// (X 1300, Y 2500).
    /// </summary>
    public bool LongSideAlongY { get; init; }

    public bool IncludeMarks { get; init; } = true;

    /// <summary>
    /// Draws the sheet's edge on the helper layer. Off, because some laser software cuts every layer
    /// it reads.
    /// </summary>
    public bool IncludeSheetEdge { get; init; }

    /// <summary>Needed by the G-code formats only.</summary>
    public RouterSettings? Router { get; init; }
}

/// <summary>A file on disk with what the worker should know it as, such as "Tấm 2: Mica sữa 3 mm".</summary>
public sealed record ExportedFile(string Path, string Title);

/// <summary>What was written. Nothing is written when any notice is a problem.</summary>
public sealed record ExportResult(IReadOnlyList<ExportedFile> Files, IReadOnlyList<Notice> Notices)
{
    /// <summary>
    /// Names already in the folder that stopped the export: ask, then set
    /// <see cref="ExportSettings.Overwrite"/>.
    /// </summary>
    public IReadOnlyList<string> ExistingFiles { get; init; } = [];

    public bool Succeeded => Files.Count > 0;
}
