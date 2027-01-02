using VietnamNest.Shop.Importing;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.LaserQuotes;

/// <summary>Turns a file that was read into table rows, keeping what the shop already chose for it.</summary>
internal static class FilledFile
{
    public static LaserFile Of(LaserFile file, ReadFile read, MaterialChoices materials)
    {
        var drawing = read.Drawing;
        var filled = file with
        {
            IsReading = false,
            Doubts = drawing.Failed ? [] : FileReport.Doubts(drawing),
            SizeDoubt = drawing.Failed ? "" : FileReport.SizeDoubt(drawing),
        };
        if (drawing.Failed)
            return filled with { Rows = [], Fault = drawing.Notices.Count > 0 ? drawing.Notices[0].Text : Unreadable };
        if (read.Items.Count == 0)
            return filled with { Rows = [], Fault = NothingClosed(filled.Doubts) };
        var guess = materials.Guess(file.Name);
        return filled with
        {
            Fault = "",
            MissingMaterial = guess.Missing,
            Rows = file.Rows.Count > 0
                ? Again(file.Rows, read.Items)
                : read.Items.Select(item => NewRow(item, guess, FileNameHints.Read(file.Name).Quantity)).ToList(),
        };
    }

    private const string Unreadable = "Không đọc được file này. Xin khách gửi lại file DXF.";

    private static string NothingClosed(IReadOnlyList<Notice> doubts) => doubts.Count > 0
        ? doubts[0].Text
        : "Không có hình kín nào để cắt. Mở Soi file để chọn lại lớp cắt.";

    private static LaserRow NewRow(LaserItem item, MaterialGuess guess, int? drawings) => new()
    {
        Id = LaserDesk.NewId(),
        Name = item.Name,
        Shape = item.Shape,
        Marks = item.Marks,
        Kind = guess.Kind,
        ThicknessMm = guess.ThicknessMm,
        MaterialId = guess.Material?.Id,
        MaterialIsGuess = guess.Kind is not null,
        PerDrawing = item.Quantity,
        Quantity = item.Quantity * (drawings ?? 1),
        QuantityIsGuess = drawings is not null,
    };

    /// <summary>The same pieces in the same order keep their rows; otherwise the first row speaks for all.</summary>
    private static IReadOnlyList<LaserRow> Again(IReadOnlyList<LaserRow> before, IReadOnlyList<LaserItem> items)
    {
        var drawings = before.Select(row => (double)row.Quantity / row.PerDrawing).Distinct().ToList();
        return items.Select((item, index) =>
        {
            var old = before.Count == items.Count ? before[index] : before[0] with { Id = LaserDesk.NewId() };
            var times = drawings.Count == 1 ? drawings[0] : (double)old.Quantity / old.PerDrawing;
            return old with
            {
                Name = item.Name,
                Shape = item.Shape,
                Marks = item.Marks,
                PerDrawing = item.Quantity,
                Quantity = Math.Max(1, (int)Math.Round(item.Quantity * times)),
            };
        }).ToList();
    }
}
