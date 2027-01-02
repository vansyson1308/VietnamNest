using System.Globalization;
using System.Text.RegularExpressions;
using Clipper2Lib;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Importing;

/// <summary>
/// Looks for signs that a drawing came in at the wrong size. People draw in whole and half millimeters,
/// so the right scale shows itself by making most sides come out round.
/// </summary>
internal static class UnitGuesser
{
    private const double LongestSheet = 12_000;

    /// <summary>A part this small is likely in another unit when the file does not name one.</summary>
    private const double SmallestUnsaid = 10;
    private const double RoundStep = 0.5;
    private const double RoundMatch = 0.006;
    private const int FewestSides = 3;
    private const int MostSides = 500;

    private static readonly Regex WrittenScale = new(
        @"(?<![a-z])(?:tl|ty le|ti le|scale|ratio)\s*[:=]?\s*1\s*[:/]\s*(\d{1,3}(?:[.,]\d+)?)(?!\d)",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    // Whole millimeters counted in points come out whole again when taken for inches, so inches stand last.
    private static readonly (double Factor, string Reason)[] Mistakes =
    [
        (25.4 / 72, "file lưu theo điểm in (pt)"),
        (25.4 / 96, "file lưu theo điểm ảnh (px)"),
        (25.4, "file vẽ theo inch"),
        (1 / 25.4, "kích thước đã bị nhân 25.4 một lần"),
    ];

    public static UnitGuess Guess(RawDrawing drawing, IReadOnlyList<DrawnPath> paths)
    {
        var guess = new UnitGuess { MmPerUnit = drawing.ScaleToMm, Stated = drawing.StatedUnit };

        // Someone has already set the size by hand.
        if (drawing.Settings.MmPerUnit != null || drawing.Settings.Scale != 1 || paths.Count == 0)
            return guess;
        var bounds = Geo.Bounds(paths.Select(path => path.Points));
        var size = Math.Max(bounds.right - bounds.left, bounds.bottom - bounds.top);
        var (factor, reason) = FromDimensions(drawing) ?? FromWrittenScale(drawing)
            ?? FromSides(drawing, paths, size) ?? FromStatedUnit(drawing, size) ?? (1, "");
        return factor == 1
            ? guess with { Reason = SizeDoubt(size, drawing.SizeIsStated) }
            : guess with { SuggestedFactor = factor, Reason = reason };
    }

    /// <summary>The guess as a notice, with both sizes so the shop can tell at a glance.</summary>
    public static Notice? ToNotice(UnitGuess guess, RectD bounds, bool sizeIsStated)
    {
        var (width, height) = (bounds.right - bounds.left, bounds.bottom - bounds.top);
        if (guess.SuggestedFactor is { } factor)
        {
            return new Notice(NoticeLevel.Warning,
                $"Kích thước có thể sai: đang là {width:0.#} × {height:0.#} mm. {guess.Reason} "
                + $"Nếu đúng vậy, hình thật là {width * factor:0.#} × {height * factor:0.#} mm. "
                + "Hỏi khách trước khi cắt.");
        }
        if (guess.Reason.Length > 0)
            return new Notice(NoticeLevel.Warning, guess.Reason);
        return sizeIsStated || guess.Stated != "px"
            ? null
            : new Notice(NoticeLevel.Warning,
                $"File không ghi kích thước thật. Đang hiểu là {width:0.#} × {height:0.#} mm. "
                + "Hỏi khách một cạnh để chỉnh tỉ lệ.");
    }

    private static (double, string)? FromDimensions(RawDrawing drawing)
    {
        var ratios = drawing.DimensionRatios.Where(ratio => ratio is > 0 and < 1e6).ToList();
        if (ratios.Count == 0)
            return null;
        var common = ratios.GroupBy(ratio => Math.Round(Math.Log(ratio) * 50)).MaxBy(g => g.Count())!;
        var factor = common.Average();
        if (common.Count() * 2 <= ratios.Count || Math.Abs(factor - 1) < 0.02)
            return null;
        if (Math.Abs(factor - Math.Round(factor)) < 0.02 * factor)
            factor = Math.Round(factor);
        return (factor, $"Số kích thước ghi trên bản vẽ gấp {factor:0.###} lần hình vẽ.");
    }

    private static (double, string)? FromWrittenScale(RawDrawing drawing)
    {
        foreach (var text in drawing.Texts.Take(1000))
        {
            var match = WrittenScale.Match(VietnameseText.Plain(text));
            if (match.Success
                && double.TryParse(match.Groups[1].Value.Replace(',', '.'), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out var factor) && factor > 1)
                return (factor, $"Trong file có ghi tỉ lệ 1:{factor:0.##}.");
        }
        return null;
    }

    private static (double, string)? FromSides(RawDrawing drawing, IReadOnlyList<DrawnPath> paths, double size)
    {
        var sides = DistinctSides(paths);
        if (sides.Count < FewestSides)
            return null;

        // Round millimeters times 25.4 are often round again, so a shape too big for any sheet is checked first.
        if (size > LongestSheet / 2 && Roundness(sides, 1 / 25.4) > 0.9)
            return (1 / 25.4, $"Chia cho 25.4 thì các cạnh ra số chẵn: {Mistakes[^1].Reason}.");
        if (Roundness(sides, 1) > 0.3)
            return null;
        var (factor, reason) = Mistakes.Where(mistake => size * mistake.Factor is > 5 and < LongestSheet)
            .MaxBy(mistake => Roundness(sides, mistake.Factor));
        return factor > 0 && Roundness(sides, factor) > 0.7
            ? (factor, $"Nhân {factor:0.#####} thì các cạnh ra số chẵn: {reason}.")
            : null;
    }

    private static (double, string)? FromStatedUnit(RawDrawing drawing, double size)
    {
        if (drawing.StatedMmPerUnit is not { } stated || stated == 1 || size * stated > LongestSheet)
            return null;

        // AutoCAD's plain template says inch even when the drawing is in millimeters.
        return stated == 25.4 && size > 100
            ? null
            : (stated, $"File ghi đơn vị là {drawing.StatedUnit}, app đang hiểu là mm.");
    }

    private static string SizeDoubt(double size, bool isStated) => size switch
    {
        > LongestSheet => $"Hình rộng {size / 1000:0.#} m, lớn hơn mọi khổ tấm. "
            + "Kiểm tra đơn vị, hoặc có nét thừa nằm xa.",
        _ when size < (isStated ? 2 : SmallestUnsaid) => $"Cả hình chỉ rộng {size:0.##} mm. Kiểm tra đơn vị của file.",
        _ => "",
    };

    private static List<double> DistinctSides(IReadOnlyList<DrawnPath> paths)
    {
        var sides = new HashSet<double>();
        foreach (var path in paths.Where(path => !path.IsCurve))
        {
            for (var i = 1; i < path.Points.Count + (path.Closed ? 1 : 0); i++)
                sides.Add(Math.Round(Geo.Distance(path.Points[i - 1], path.Points[i % path.Points.Count]), 6));
            if (sides.Count > MostSides)
                break;
        }
        foreach (var round in paths.Where(path => path is { IsCurve: true, Closed: true }).Take(MostSides))
        {
            // A circle is given by its diameter.
            var bounds = Geo.Bounds([round.Points]);
            var (width, height) = (bounds.right - bounds.left, bounds.bottom - bounds.top);
            if (Math.Abs(width - height) < 1e-3 * width)
                sides.Add(Math.Round(width, 6));
        }
        return sides.Where(side => side > 0.2).ToList();
    }

    private static double Roundness(List<double> sides, double factor)
    {
        var round = sides.Count(side =>
        {
            var steps = side * factor / RoundStep;
            return steps > 0.9 && Math.Abs(steps - Math.Round(steps)) * RoundStep < RoundMatch;
        });
        return (double)round / sides.Count;
    }
}
