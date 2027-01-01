using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Workflows;

/// <summary>Cuts what the steps report down to what someone reads: worst first, nothing twice, few lines.</summary>
internal static class NoticeDigest
{
    private const int MostLines = 6;

    public static IReadOnlyList<Notice> Of(IEnumerable<Notice> notices)
    {
        var distinct = notices.GroupBy(notice => notice.Text).Select(Together)
            .OrderByDescending(notice => notice.Level).ToList();
        var problems = distinct.Count(notice => notice.Level == NoticeLevel.Problem);
        var shown = Math.Max(MostLines - 1, problems);
        if (distinct.Count <= Math.Max(MostLines, problems))
            return distinct;
        var hidden = distinct.Skip(shown).ToList();
        var level = hidden.Max(notice => notice.Level);
        var rest = new Notice(level, $"Còn {hidden.Count} lưu ý nhỏ hơn, bấm từng chữ để xem.")
        {
            Glyphs = hidden.SelectMany(notice => notice.Glyphs).Distinct().Order().ToList(),
        };
        return [.. distinct.Take(shown), rest];
    }

    private static Notice Together(IGrouping<string, Notice> same) => new(same.Max(notice => notice.Level), same.Key)
    {
        Glyphs = same.SelectMany(notice => notice.Glyphs).Distinct().Order().ToList(),
    };
}
