using System.Globalization;
using Clipper2Lib;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Importing;

/// <summary>What <see cref="FileDoctor"/> found in a set of cut lines and what it made of them.</summary>
public sealed record DoctorResult
{
    public IReadOnlyList<ImportedPiece> Pieces { get; init; } = [];
    public IReadOnlyList<OpenPath> OpenPaths { get; init; } = [];
    public IReadOnlyList<FileIssue> Issues { get; init; } = [];
    public double CutLengthBeforeMm { get; init; }
    public double CutLengthAfterMm { get; init; }
    public double DuplicateLengthMm { get; init; }

    internal IReadOnlyList<Loop> Loops { get; init; } = [];
}

/// <summary>
/// Looks over the lines of a customer's file. Small gaps and double lines are put right; everything
/// that would change the customer's drawing is only reported.
/// </summary>
public static class FileDoctor
{
    private const int MostIssuesOfAKind = 50;

    /// <summary>Checks lines meant to be cut, all taken together whatever layer they are on.</summary>
    public static DoctorResult Examine(IReadOnlyList<DrawnPath> paths, ImportSettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var keys = new List<string>();
        var grouped = new List<(DrawnPath, int)>(paths.Count);
        var numbers = new Dictionary<string, int>();
        foreach (var path in paths)
        {
            var key = GroupKey(path);
            if (!numbers.TryGetValue(key, out var number))
            {
                numbers.Add(key, number = keys.Count);
                keys.Add(key);
            }
            grouped.Add((path, number));
        }

        // Numbers in messages keep their decimal point on a Vietnamese Windows.
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            return Examine(grouped, keys, settings ?? new ImportSettings(), CancellationToken.None);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    internal static string GroupKey(DrawnPath path) =>
        string.Join(" | ", new[] { path.Layer, path.Color, path.IsDashed ? "nét đứt" : "" }
            .Where(part => part.Length > 0));

    internal static DoctorResult Examine(List<(DrawnPath Path, int Group)> paths, IReadOnlyList<string> groups,
        ImportSettings settings, CancellationToken cancel)
    {
        var issues = new List<FileIssue>();
        var cleaner = new LineCleaner(settings, issues);
        cleaner.Run(paths);
        cancel.ThrowIfCancellationRequested();

        var finder = new OutlineFinder(settings, issues);
        finder.Run(cleaner.Loops, cleaner.Pieces);
        cancel.ThrowIfCancellationRequested();

        var loops = settings.RemoveFrame ? WithoutFrame(finder.Loops) : finder.Loops;
        var open = finder.Open.Select(line => ToOpenPath(line.Points, groups[line.Group], finder.Open)).ToList();
        ReportOpen(open, issues);
        new CloseLines(settings, issues, cancel).Check(loops, finder.Open);
        ReportSizes(loops, settings, issues);
        ReportFrame(loops, issues);

        return new DoctorResult
        {
            Loops = loops,
            Pieces = Nesting.Pieces(loops, groups, cancel),
            OpenPaths = open,
            Issues = Shorten(issues),
            CutLengthBeforeMm = cleaner.LengthBefore,
            CutLengthAfterMm = loops.Sum(loop => loop.Length)
                + open.Sum(line => Geo.PathLength(line.Points, false)),
            DuplicateLengthMm = cleaner.DuplicateLength,
        };
    }

    // The gap a worker looks for is to the nearest other loose end, which may belong to another line.
    private static OpenPath ToOpenPath(PathD points, string group, List<(PathD Points, int Group)> all)
    {
        var gap = Geo.Distance(points[0], points[^1]);
        if (all.Count > 2000)
            return new OpenPath(points, group, gap);
        foreach (var (other, _) in all)
        {
            if (ReferenceEquals(other, points))
                continue;
            foreach (var end in new[] { other[0], other[^1] })
                gap = Math.Min(gap, Math.Min(Geo.Distance(end, points[0]), Geo.Distance(end, points[^1])));
        }
        return new OpenPath(points, group, gap);
    }

    private static void ReportOpen(List<OpenPath> open, List<FileIssue> issues)
    {
        foreach (var line in open)
        {
            var length = Geo.PathLength(line.Points, false);
            var isGap = line.GapMm > 0 && line.GapMm < Math.Min(10, length / 2);
            var at = line.Points[^1];
            issues.Add(isGap
                ? new FileIssue(IssueKind.Gap, NoticeLevel.Problem,
                    $"Nét hở {line.GapMm:0.00} mm, hình chưa kín. Nối lại trong file vẽ.", at.x, at.y)
                {
                    SizeMm = line.GapMm,
                }
                : new FileIssue(IssueKind.OpenLine, NoticeLevel.Warning,
                    $"Nét dài {length:0.0} mm không thuộc hình kín nào. Xóa đi, hoặc để ở lớp khắc nếu là nét khắc.",
                    at.x, at.y));
        }
    }

    private static void ReportSizes(List<Loop> loops, ImportSettings settings, List<FileIssue> issues)
    {
        foreach (var loop in loops)
        {
            var (x, y) = (loop.Center.x, loop.Center.y);
            if (Math.Max(loop.Width, loop.Height) < settings.SmallestShapeMm)
            {
                issues.Add(new FileIssue(IssueKind.TooSmall, NoticeLevel.Warning,
                    $"Hình quá nhỏ, {loop.Width:0.00} × {loop.Height:0.00} mm. Có thể là vết thừa, kiểm lại.", x, y));
            }
            else if (settings.ThicknessMm is { } thickness && Math.Min(loop.Width, loop.Height) < thickness)
            {
                issues.Add(new FileIssue(IssueKind.HoleNarrowerThanSheet, NoticeLevel.Warning,
                    $"Hình rộng {Math.Min(loop.Width, loop.Height):0.0} mm, nhỏ hơn bề dày tấm {thickness:0.##} mm. "
                    + "Dễ cháy, méo hoặc không rơi lõi.", x, y)
                {
                    SizeMm = Math.Min(loop.Width, loop.Height),
                });
            }
        }
    }

    private static void ReportFrame(List<Loop> loops, List<FileIssue> issues)
    {
        foreach (var frame in Frames(loops))
        {
            issues.Add(new FileIssue(IssueKind.FrameAroundParts, NoticeLevel.Warning,
                $"Có khung {frame.Width:0.#} × {frame.Height:0.#} mm bao quanh các chi tiết, "
                + "nên chi tiết bị hiểu là lỗ. "
                + "Nếu là khung tấm hoặc khung bản vẽ thì bấm Bỏ khung.", frame.Center.x, frame.Center.y));
        }
    }

    private static List<Loop> WithoutFrame(List<Loop> loops) => loops.Except(Frames(loops)).ToList();

    /// <summary>
    /// Plain rectangles round shapes that have holes of their own, or round several shapes when the
    /// rectangle is the size of a sheet of metal or paper.
    /// </summary>
    private static List<Loop> Frames(List<Loop> loops)
    {
        var frames = new List<Loop>();
        foreach (var loop in loops.Where(IsRectangle))
        {
            if (loops.Any(other => Holds(other.Bounds, loop.Bounds) && !frames.Contains(other)))
                continue;
            var inside = loops.Where(other => Holds(loop.Bounds, other.Bounds)).ToList();
            if (inside.Count < 2)
                continue;
            if (IsSheetSize(loop) || inside.Count(other => inside.Any(hole => Holds(other.Bounds, hole.Bounds))) > 1)
                frames.Add(loop);
        }
        return frames;
    }

    private static bool IsRectangle(Loop loop) =>
        !loop.IsCurve && loop.Points.Count is >= 4 and <= 8 && loop.Area > 0.999 * loop.Width * loop.Height;

    private static bool IsSheetSize(Loop loop)
    {
        (double, double)[] sizes =
        [
            (1220, 2440), (1000, 2000), (1250, 2500), (1500, 3000), (1500, 6000), (2000, 6000), (900, 1300),
            (1300, 2500), (600, 900), (210, 297), (297, 420), (420, 594), (594, 841), (841, 1189),
        ];
        var (shorter, longer) = (Math.Min(loop.Width, loop.Height), Math.Max(loop.Width, loop.Height));
        return sizes.Any(size => Math.Abs(shorter - size.Item1) < 1 && Math.Abs(longer - size.Item2) < 1);
    }

    private static bool Holds(RectD outer, RectD inner) =>
        inner.left > outer.left && inner.right < outer.right && inner.top > outer.top && inner.bottom < outer.bottom;

    private static List<FileIssue> Shorten(List<FileIssue> issues)
    {
        var shown = new List<FileIssue>();
        foreach (var kind in issues.GroupBy(issue => (issue.Kind, issue.Level)))
        {
            shown.AddRange(kind.Take(MostIssuesOfAKind));
            var more = kind.Count() - MostIssuesOfAKind;
            if (more > 0)
                shown.Add(new FileIssue(kind.Key.Kind, kind.Key.Level, $"Và {more} chỗ khác giống như vậy.")
                {
                    Fixed = kind.First().Fixed,
                });
        }
        return [.. shown.OrderByDescending(issue => issue.Level)];
    }
}
