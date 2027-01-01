using Clipper2Lib;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Importing;

/// <summary>Ends reading with a sentence for the shop.</summary>
internal sealed class ImportStoppedException(string text, Exception? cause = null) : Exception(text, cause);

/// <summary>What a file reader hands over, and the one place it counts what it has read.</summary>
internal sealed class RawDrawing(ImportSettings settings, CancellationToken cancel)
{
    // Farther out than this a coordinate is damage, not a drawing.
    private const double FarthestMm = 1e8;

    private readonly List<DrawnPath> paths = [];
    private readonly Dictionary<string, int> skipped = [];
    private readonly Dictionary<string, int> hiddenLayers = [];
    private int points;
    private int damaged;

    public ImportSettings Settings => settings;
    public CurveFlattener Curves { get; } = new(settings.ChordMm > 0 ? settings.ChordMm : 0.01);
    public IReadOnlyList<DrawnPath> Paths => paths;
    public List<Notice> Notices { get; } = [];

    /// <summary>Lettering found as text, for the notice and for a scale written on the drawing.</summary>
    public List<string> Texts { get; } = [];
    public int Images { get; set; }
    public int PageCount { get; set; } = 1;

    /// <summary>Millimeters per drawing unit, before <see cref="ImportSettings.Scale"/>.</summary>
    public double MmPerUnit { get; set; } = 1;

    /// <summary>The unit the file names, or empty.</summary>
    public string StatedUnit { get; set; } = "";

    /// <summary>Millimeters per unit the file states, when that is not what was used.</summary>
    public double? StatedMmPerUnit { get; set; }

    /// <summary>False when the size had to be assumed.</summary>
    public bool SizeIsStated { get; set; } = true;

    /// <summary>For each dimension with typed text: the typed number over the drawn length, in units.</summary>
    public List<double> DimensionRatios { get; } = [];

    public double ScaleToMm => MmPerUnit * settings.Scale;

    public void Add(DrawnPath path)
    {
        cancel.ThrowIfCancellationRequested();
        if (path.Points.Count == 0)
            return;
        if (path.Points.Any(IsDamaged))
        {
            damaged++;
            return;
        }

        points += path.Points.Count;
        paths.Add(path);
        if (paths.Count > settings.Limits.MaxPaths || points > settings.Limits.MaxPoints)
            throw new ImportStoppedException(
                $"File quá nhiều nét (hơn {paths.Count:0} nét, {points:0} điểm). Xóa bớt phần không cắt rồi lưu lại.");
    }

    /// <summary>Counts something that was left out, by the words the shop reads.</summary>
    public void Skip(string what) => skipped[what] = skipped.GetValueOrDefault(what) + 1;

    public void SkipHidden(string layer) => hiddenLayers[layer] = hiddenLayers.GetValueOrDefault(layer) + 1;

    public void AddText(string text)
    {
        var clean = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (clean.Length > 0)
            Texts.Add(clean);
    }

    public void CheckDepth(int depth)
    {
        cancel.ThrowIfCancellationRequested();
        if (depth > settings.Limits.MaxDepth)
            throw new ImportStoppedException(
                "File có quá nhiều nhóm lồng trong nhau. Bung hết nhóm (block) rồi lưu lại.");
    }

    /// <summary>The notices that come from counting, in the order the shop should read them.</summary>
    public IEnumerable<Notice> CountedNotices()
    {
        if (Texts.Count > 0)
            yield return new Notice(NoticeLevel.Warning,
                $"Có {Texts.Count} chữ chưa chuyển thành đường cong: {Sample(Texts)}. Chữ này không được cắt. "
                + "Trong Corel chọn chữ rồi bấm Ctrl+Q, Illustrator bấm Ctrl+Shift+O, sau đó lưu lại file.");
        if (Images > 0)
            yield return new Notice(NoticeLevel.Warning,
                $"Có {Images} ảnh trong file. Ảnh không cắt được, phải vẽ lại thành nét.");
        if (hiddenLayers.Count > 0)
            yield return new Notice(NoticeLevel.Info,
                $"Bỏ qua {hiddenLayers.Values.Sum()} nét trên lớp đang tắt: {Sample(hiddenLayers.Keys)}.");
        foreach (var (what, count) in skipped)
            yield return new Notice(NoticeLevel.Warning, $"Bỏ qua {count} {what}.");
        if (damaged > 0)
            yield return new Notice(NoticeLevel.Warning, $"Bỏ qua {damaged} nét có tọa độ hỏng hoặc quá xa.");
    }

    private static string Sample(IEnumerable<string> names)
    {
        var all = names.Distinct().ToList();
        var shown = string.Join(", ", all.Take(5)
            .Select(name => $"\"{(name.Length > 30 ? name[..30] + "…" : name)}\""));
        return all.Count > 5 ? $"{shown} và {all.Count - 5} chỗ khác" : shown;
    }

    private static bool IsDamaged(PointD point) =>
        !(Math.Abs(point.x) < FarthestMm && Math.Abs(point.y) < FarthestMm);
}
