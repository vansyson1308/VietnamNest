using VietnamNest.Shop.Importing;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.LaserQuotes;

/// <summary>A size the file may really have, with what it makes of the drawing.</summary>
/// <param name="Factor">Times the size shown now.</param>
public sealed record SizeChoice(string Name, double Factor, double WidthMm, double HeightMm, bool IsLikely)
{
    public string SizeText => $"{PriceText.Number(WidthMm, 1)} × {PriceText.Number(HeightMm, 1)} mm";
}

/// <summary>A file's faults in a few sentences: equal ones are counted together, worst first.</summary>
public static class FileReport
{
    private const double MostJoinMm = 5;

    /// <summary>What the app could not put right by itself; for the size see <see cref="SizeDoubt"/>.</summary>
    public static IReadOnlyList<Notice> Doubts(ImportedDrawing drawing)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        var open = drawing.Issues.Where(issue =>
            !issue.Fixed && issue.Level != NoticeLevel.Info && issue.Kind != IssueKind.WrongSize);
        var doubts = open.GroupBy(issue => issue.Kind).Select(Together)
            .Concat(drawing.ReadingNotes.Where(note => note.Level != NoticeLevel.Info));
        return [.. doubts.OrderByDescending(notice => notice.Level)];
    }

    public static string SizeDoubt(ImportedDrawing drawing) =>
        drawing.Issues.FirstOrDefault(issue => issue.Kind == IssueKind.WrongSize)?.Text ?? "";

    /// <summary>What was put right, and what that took off the cut, for example "12.40 m nét cắt còn 10.10 m".</summary>
    public static IReadOnlyList<string> Repairs(ImportedDrawing drawing)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        var texts = new List<string>();
        var joined = drawing.Issues.Count(issue => issue is { Fixed: true, Kind: IssueKind.Gap });
        var thinned = drawing.Issues.Count(issue => issue is { Fixed: true, Kind: IssueKind.DenseCurve });
        if (drawing.DuplicateLengthMm > 0.5)
            texts.Add($"Đã bỏ {PriceText.Number(drawing.DuplicateLengthMm / 1000)} m nét vẽ trùng.");
        if (joined > 0)
            texts.Add($"Đã nối {joined} chỗ hở nhỏ.");
        if (thinned > 0)
            texts.Add($"Đã rút gọn {thinned} đường cong có quá nhiều điểm.");
        texts.AddRange(drawing.Issues.Where(issue => issue is { Fixed: true, Kind: IssueKind.ZeroLength })
            .Select(issue => $"Đã b{issue.Text[1..]}"));
        if (texts.Count > 0 && Math.Abs(drawing.CutLengthBeforeMm - drawing.CutLengthAfterMm) >= 5)
        {
            texts.Add($"Nét cắt từ {PriceText.Number(drawing.CutLengthBeforeMm / 1000)} m còn "
                + $"{PriceText.Number(drawing.CutLengthAfterMm / 1000)} m.");
        }
        return texts;
    }

    /// <summary>The gap to ask the importer to join so that no reported gap is left; null when that is no help.</summary>
    public static double? JoinAllGaps(ImportedDrawing drawing)
    {
        var gaps = drawing.Issues.Where(issue => issue is { Fixed: false, Kind: IssueKind.Gap, SizeMm: not null })
            .Select(issue => issue.SizeMm!.Value).ToList();
        return gaps.Count > 0 && gaps.Max() <= MostJoinMm ? Math.Ceiling(gaps.Max() * 100 + 1) / 100 : null;
    }

    /// <summary>The sizes to choose from, as it is now first. Sizes no sheet could hold are left out.</summary>
    public static IReadOnlyList<SizeChoice> Sizes(ImportedDrawing drawing, FileChoices choices)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        ArgumentNullException.ThrowIfNull(choices);
        var factors = new List<(string Name, double Factor)>
        {
            ("Để nguyên", 1),
            ("Vẽ theo inch", 25.4),
            ("Đã bị nhân 25.4", 1 / 25.4),
            ("Vẽ tỉ lệ 1:10", 10),
            ("Vẽ theo điểm in (pt)", 25.4 / 72),
        };
        if (drawing.Units.SuggestedFactor is { } likely && factors.All(item => !IsSame(item.Factor, likely)))
            factors.Insert(1, ($"Nhân {PriceText.Number(likely, 4)}", likely));
        if (!IsSame(choices.Scale, 1) && factors.All(item => !IsSame(item.Factor, 1 / choices.Scale)))
            factors.Add(("Cỡ lúc mới mở", 1 / choices.Scale));
        return factors.Select(item => new SizeChoice(item.Name, item.Factor, drawing.WidthMm * item.Factor,
                drawing.HeightMm * item.Factor,
                drawing.Units.SuggestedFactor is { } factor && IsSame(factor, item.Factor)))
            .Where(size => size.Factor == 1 || size.IsLikely
                || Math.Max(size.WidthMm, size.HeightMm) is >= 5 and <= 6000)
            .ToList();
    }

    private static Notice Together(IGrouping<IssueKind, FileIssue> issues)
    {
        var worst = issues.MaxBy(issue => issue.Level)!;
        var count = issues.Count();
        return new Notice(worst.Level, count == 1 ? worst.Text : $"{count} chỗ giống nhau. Chỗ đầu: {worst.Text}");
    }

    private static bool IsSame(double a, double b) => Math.Abs(a - b) <= 1e-6 * Math.Max(a, b);
}
