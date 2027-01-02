using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Importing;

/// <summary>Where reading stops, so that a broken or hostile file ends in a sentence instead of a hang.</summary>
public sealed record ImportLimits
{
    public long MaxFileBytes { get; init; } = 60L * 1024 * 1024;

    /// <summary>Largest size one packed PDF stream may unpack to.</summary>
    public int MaxUnpackedBytes { get; init; } = 200 * 1024 * 1024;

    public int MaxPaths { get; init; } = 300_000;
    public int MaxPoints { get; init; } = 3_000_000;

    /// <summary>Blocks inside blocks, groups inside groups, forms inside forms.</summary>
    public int MaxDepth { get; init; } = 32;

    public TimeSpan MaxTime { get; init; } = TimeSpan.FromSeconds(60);
}

/// <summary>How to read a customer's file. The defaults suit a file nobody has looked at yet.</summary>
public sealed record ImportSettings
{
    /// <summary>
    /// Millimeters one drawing unit stands for. Null takes what an SVG or PDF states, and one
    /// millimeter per unit for DXF and DWG, whatever unit their header names.
    /// </summary>
    public double? MmPerUnit { get; init; }

    /// <summary>Multiplies the finished size: 10 for a drawing made at 1:10.</summary>
    public double Scale { get; init; } = 1;

    /// <summary>1-based page of a PDF or AI file.</summary>
    public int Page { get; init; } = 1;

    /// <summary>Two line ends this close are joined; wider gaps are only reported.</summary>
    public double JoinGapMm { get; init; } = 0.2;

    /// <summary>Largest distance between a curve and the chords that replace it.</summary>
    public double ChordMm { get; init; } = Region.ArcTolerance;

    /// <summary>A gap or web narrower than this burns away. Zero skips the check.</summary>
    public double KerfMm { get; init; } = 0.2;

    /// <summary>When known, holes narrower than the sheet is thick are reported.</summary>
    public double? ThicknessMm { get; init; }

    /// <summary>Closed shapes smaller than this in both directions are reported.</summary>
    public double SmallestShapeMm { get; init; } = 1;

    /// <summary>Takes out a rectangle drawn round all the parts, such as a sheet or title frame.</summary>
    public bool RemoveFrame { get; init; }

    /// <summary>What each group is for, by <see cref="ShapeGroup.Key"/>; others are judged by their name.</summary>
    public IReadOnlyDictionary<string, PathUse> Uses { get; init; } = new Dictionary<string, PathUse>();

    public ImportLimits Limits { get; init; } = new();
}

/// <summary>One line of a drawing in millimeters, Y up, curves already turned into short chords.</summary>
public sealed record DrawnPath(PathD Points, bool Closed, string Layer = "", string Color = "")
{
    /// <summary>True when the chords stand for a curve, so they match another copy only closely.</summary>
    public bool IsCurve { get; init; }

    /// <summary>The edge of a filled area with no line on it: it says nothing when a line runs there too.</summary>
    public bool FromFill { get; init; }

    /// <summary>Drawn dashed or as a center line: help for the reader, not a cut.</summary>
    public bool IsDashed { get; init; }
}

public enum IssueKind
{
    /// <summary>Two line ends that do not meet.</summary>
    Gap,

    /// <summary>A line that is part of no closed shape.</summary>
    OpenLine,

    /// <summary>A line drawn twice, whole or in part.</summary>
    Duplicate,
    ZeroLength,

    /// <summary>A shape that crosses itself.</summary>
    SelfCrossing,

    /// <summary>Two shapes that cross each other.</summary>
    ShapesCross,

    /// <summary>Two closed shapes that share an edge, which is cut twice.</summary>
    SharedEdge,
    TooSmall,

    /// <summary>Narrower than the sheet is thick.</summary>
    HoleNarrowerThanSheet,

    /// <summary>Less material or less space between two cuts than the cut is wide.</summary>
    NarrowerThanKerf,

    /// <summary>A rectangle round everything turns the parts into holes.</summary>
    FrameAroundParts,

    /// <summary>A line on the cut layer from edge to edge cuts a part in two.</summary>
    SplitsPart,

    /// <summary>A curve made of far more points than it needs.</summary>
    DenseCurve,
    WrongSize,
}

/// <summary>One thing wrong with the file, in words for the shop.</summary>
/// <param name="X">Where it is, in the same coordinates as the shapes; null for the whole file.</param>
public sealed record FileIssue(IssueKind Kind, NoticeLevel Level, string Text, double? X = null, double? Y = null)
{
    /// <summary>True when the shapes already have it put right.</summary>
    public bool Fixed { get; init; }

    /// <summary>The width of the gap, or the length drawn twice, when the issue has one.</summary>
    public double? SizeMm { get; init; }
}

/// <summary>Everything drawn on one layer in one color.</summary>
public sealed record ShapeGroup
{
    /// <summary>Names the group in <see cref="ImportSettings.Uses"/>.</summary>
    public required string Key { get; init; }
    public string Layer { get; init; } = "";

    /// <summary>"#RRGGBB", or the name of a spot color.</summary>
    public string Color { get; init; } = "";
    public bool IsDashed { get; init; }
    public PathUse Use { get; init; }

    /// <summary>The group's closed shapes with holes taken out, looking at this group alone.</summary>
    public IReadOnlyList<Region> Shapes { get; init; } = [];

    /// <summary>Length of the lines in the group after cleaning.</summary>
    public double LengthMm { get; init; }
}

/// <summary>A line that closes no shape. <paramref name="GapMm"/> is the distance between its two ends.</summary>
public sealed record OpenPath(PathD Points, string Group, double GapMm);

/// <summary>One separate piece: its outer edge with its holes, whatever layer they were drawn on.</summary>
public sealed record ImportedPiece(Region Shape, IReadOnlyList<MarkPath> Marks, string Group);

/// <summary>What the file says about its size, and a better guess when that looks wrong. It changes nothing.</summary>
public sealed record UnitGuess
{
    /// <summary>Millimeters per drawing unit used for the shapes.</summary>
    public double MmPerUnit { get; init; } = 1;

    /// <summary>"mm", "inch", "px"…: what the file itself says, or empty.</summary>
    public string Stated { get; init; } = "";

    /// <summary>Multiply the size by this to get the likely real size; null when nothing looks wrong.</summary>
    public double? SuggestedFactor { get; init; }

    /// <summary>Why, in words for the shop.</summary>
    public string Reason { get; init; } = "";
}

/// <summary>
/// A customer's file as clean shapes in millimeters. Reading never throws for a bad file: see <see cref="Failed"/>.
/// </summary>
public sealed record ImportedDrawing
{
    public required string FileName { get; init; }

    /// <summary>True when nothing usable was read; <see cref="Notices"/> says why.</summary>
    public bool Failed { get; init; }

    /// <summary>The drawing by layer and color, in the order the file lists them.</summary>
    public IReadOnlyList<ShapeGroup> Shapes { get; init; } = [];

    /// <summary>The pieces that come off the sheet, from every group that is cut.</summary>
    public IReadOnlyList<ImportedPiece> Pieces { get; init; } = [];

    public IReadOnlyList<OpenPath> OpenPaths { get; init; } = [];

    /// <summary>Lines to engrave, from every group meant for it.</summary>
    public IReadOnlyList<MarkPath> Marks { get; init; } = [];

    /// <summary>The lines meant to be cut as the file holds them, faults and all, to compare with.</summary>
    public IReadOnlyList<DrawnPath> Before { get; init; } = [];

    public UnitGuess Units { get; init; } = new();

    /// <summary>Bounds of everything that is cut or engraved; top is the smallest Y.</summary>
    public RectD BoundsMm { get; init; }

    public int PageCount { get; init; } = 1;

    /// <summary>
    /// What was left out of the shapes or taken for something else: text, pictures, objects that cannot be read,
    /// other pages, layers not cut. The part may then lack a hole, so a warning here must reach the shop.
    /// </summary>
    public IReadOnlyList<Notice> ReadingNotes { get; init; } = [];

    /// <summary>Everything to say about the file: its size, <see cref="ReadingNotes"/> and what was mended.</summary>
    public IReadOnlyList<Notice> Notices { get; init; } = [];
    public IReadOnlyList<FileIssue> Issues { get; init; } = [];
    public IReadOnlyList<FileIssue> Fixes => Issues.Where(issue => issue.Fixed).ToList();

    /// <summary>What the machine would have traveled with the file as sent.</summary>
    public double CutLengthBeforeMm { get; init; }
    public double CutLengthAfterMm { get; init; }

    /// <summary>Length drawn more than once, already taken out.</summary>
    public double DuplicateLengthMm { get; init; }

    public double WidthMm => BoundsMm.right - BoundsMm.left;
    public double HeightMm => BoundsMm.bottom - BoundsMm.top;
}
