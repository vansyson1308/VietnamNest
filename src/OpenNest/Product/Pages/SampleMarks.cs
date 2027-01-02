#nullable enable
using System.Collections.Generic;
using System.Linq;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages;

/// <summary>Points out the sample numbers that are only assumed, until the shop types its own over them.</summary>
internal static class SampleMarks
{
    private const string Legend = "Ô nền cam là số ước chừng, chưa có nguồn: sửa trước.";

    private static readonly PriceBook Sample = SamplePrices.Create();

    private static readonly HashSet<string> GuessedGeneral =
    [
        "Một đơn ít nhất", "Hao hụt tấm", "Cộng vào giá tấm khi bán kèm cắt",
        "Chi phí chung: thuê xưởng, điện, hao máy", "Lãi mong muốn", "Hệ số giờ máy",
    ];

    public static PriceSheet On(PriceTab tab, PriceSheet sheet, CustomerKind customer)
    {
        var original = PriceSheets.Make(tab, Sample, customer).Lines.ToDictionary(line => line.Id);
        var isMarked = false;
        var lines = sheet.Lines.Select(line => original.TryGetValue(line.Id, out var known) ? Mark(line, known) : line)
            .ToList();
        return sheet with { Lines = lines, Hint = isMarked ? $"{sheet.Hint} {Legend}" : sheet.Hint };

        PriceLine Mark(PriceLine line, PriceLine known) => line with
        {
            Cells = line.Cells.Select((cell, column) =>
            {
                if (!cell.IsEditable || cell.Text.Length == 0 || cell.Text != known.Cells[column].Text
                    || !IsGuess(tab, line, column))
                    return cell;
                isMarked = true;
                return cell with { IsGuess = true };
            }).ToList(),
        };
    }

    private static bool IsGuess(PriceTab tab, PriceLine line, int column) => tab switch
    {
        PriceTab.Sheets => column == 4 && SampleGuesses.IsSheetPrice(line.Id.Split('/')[0]),
        PriceTab.Returns => column == 2 && SampleGuesses.IsReturnPrice(HeightOf(line.Id)),
        PriceTab.Lighting => column == 6 && SampleGuesses.IsSupplyPrice(line.Id),
        PriceTab.Work => column == 2,
        PriceTab.Signs => column == 2 && SampleGuesses.IsCentimeterPrice(line.Id),
        PriceTab.Cutting => IsCuttingGuess(Sample.CutRates[int.Parse(line.Id)], column),
        _ => column == 1 && GuessedGeneral.Contains(line.Id),
    };

    private static bool IsCuttingGuess(CutRate rate, int column) => column switch
    {
        2 => SampleGuesses.IsMeterPrice(rate),
        3 => SampleGuesses.IsPiercePrice(rate),
        4 => SampleGuesses.IsSpeed(rate),

        // No pierce time has a published source.
        5 => true,
        _ => false,
    };

    /// <summary>The height a line "thanh-nhom-0.6/2" stands for.</summary>
    private static double HeightOf(string lineId)
    {
        var parts = lineId.Split('/');
        return parts.Length < 2 ? 50 : Sample.Returns.First(item => item.Id == parts[0]).Heights[int.Parse(parts[1])]
            .HeightMm;
    }
}
