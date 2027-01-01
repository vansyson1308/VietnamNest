using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.LaserQuotes;

/// <summary>Works out what the laser page shows from what was typed.</summary>
internal sealed class LaserDeskBuilder(LaserDesk desk, PriceBook prices)
{
    private const int MostNotices = 6;

    private readonly LaserDraft draft = desk.Draft;
    private readonly LaserJob job = desk.Draft.ToJob();

    public LaserDeskView Build()
    {
        var estimate = LaserPricer.Estimate(job, desk.Layout?.Plans ?? [], prices);
        var rows = Rows(estimate);
        var (next, hint, can) = Next(rows, estimate);
        var counted = rows.Where(row => row.Row is not null).ToList();
        return new LaserDeskView
        {
            Rows = rows,
            Estimate = estimate,
            Quote = desk.SavedQuote ?? Price(estimate),
            ShowsSavedPrices = desk.SavedQuote is not null,
            Notices = Notices(rows, estimate),
            Next = next,
            NextHint = hint,
            CanDoNext = can,
            CanSave = job.Items.Count > 0 && Waiting(rows).Count == 0 && IsPriced(estimate) && !desk.IsLocked,
            IsChanged = desk.IsChanged,
            IsLocked = desk.IsLocked,
            PieceCount = counted.Sum(row => row.Row!.Quantity),
            CutMeters = counted.Sum(row => row.CutMeters),
            Pierces = counted.Sum(row => row.Pierces),
            WeightKg = counted.Sum(row => row.WeightKg),
        };
    }

    private Quote Price(LaserEstimate estimate)
    {
        var quote = QuoteBuilder.ForLaser(estimate, draft.Extras, prices);
        return draft.DiscountPercent is { } percent ? quote with { DiscountPercent = percent } : quote;
    }

    private List<LaserRowView> Rows(LaserEstimate estimate)
    {
        var priced = estimate.Items.ToDictionary(item => item.ItemIndex);
        var index = 0;
        var rows = new List<LaserRowView>();
        foreach (var file in draft.Files)
        {
            if (file.Rows.Count == 0)
                rows.Add(WithoutRows(file));
            foreach (var row in file.Rows)
            {
                var price = row.MaterialId is null ? null : priced.GetValueOrDefault(index++);
                rows.Add(ViewOf(file, row, price));
            }
        }
        return rows;
    }

    private static LaserRowView WithoutRows(LaserFile file) => new()
    {
        File = file,
        State = file.IsReading ? RowState.Reading : RowState.Unreadable,
        Problem = file.IsReading ? "Đang đọc file…" : file.Fault,
    };

    private LaserRowView ViewOf(LaserFile file, LaserRow row, LaserItemPrice? price)
    {
        var measure = ShapeMeasure.Of(row.Shape);
        var material = prices.Material(row.MaterialId ?? "");
        var (state, problem) = Look(file, row, measure, material);
        return new LaserRowView
        {
            File = file,
            Row = row,
            State = state,
            Problem = problem,
            CutMeters = measure.CutMeters * row.Quantity,
            Pierces = measure.Pierces * row.Quantity,
            WeightKg = material?.WeightKg(measure.AreaMm2) * row.Quantity ?? 0,
            CuttingVnd = price?.CuttingVnd * row.Quantity,
        };
    }

    private static (RowState State, string Problem) Look(LaserFile file, LaserRow row, ShapeMeasure measure,
        SheetMaterial? material)
    {
        if (file.IsReading)
            return (RowState.Reading, "Đang đọc lại file…");
        if (material is null)
            return (RowState.Blocked, MaterialProblem(file, row));
        if (!measure.FitsOn(material))
        {
            return (RowState.Blocked, $"Chi tiết {PriceText.Number(measure.WidthMm, 0)} × "
                + $"{PriceText.Number(measure.HeightMm, 0)} mm lớn hơn khổ tấm. Thêm khổ tấm ở Bảng giá, "
                + "hoặc xem lại cỡ file.");
        }
        if (file.SizeDoubt.Length > 0)
            return (RowState.Doubtful, file.SizeDoubt);
        if (file.Doubts.Count > 0)
            return (RowState.Doubtful, file.Doubts[0].Text);
        if (measure.SmallestHoleMm < material.ThicknessMm)
        {
            return (RowState.Doubtful, $"Lỗ nhỏ nhất {PriceText.Number(measure.SmallestHoleMm.Value, 1)} mm, hẹp hơn "
                + $"bề dày {PriceText.Number(material.ThicknessMm)} mm. Dễ cháy hoặc không rơi lõi.");
        }
        return row.HasGuess
            ? (RowState.Guessed, "Đoán từ tên file. Xem lại vật liệu, độ dày và số lượng.")
            : (RowState.Ready, "");
    }

    private static string MaterialProblem(LaserFile file, LaserRow row)
    {
        if (row.MaterialId is not null)
            return "Vật liệu này không còn trong bảng giá. Chọn vật liệu khác.";
        if (file.MissingMaterial.Length > 0 && (row.Kind is null || row.MaterialIsGuess))
            return $"Tên file ghi {file.MissingMaterial}, bảng giá chưa có. Chọn vật liệu, độ dày khác.";
        if (row.Kind is null)
            return "Chọn vật liệu và độ dày.";
        return row.ThicknessMm is { } thickness
            ? $"Bảng giá chưa có {row.Kind} {PriceText.Number(thickness)} mm. Chọn độ dày khác hoặc thêm ở Bảng giá."
            : "Chọn độ dày.";
    }

    private (LaserStep, string, bool) Next(List<LaserRowView> rows, LaserEstimate estimate)
    {
        if (desk.IsLocked)
            return (LaserStep.StartNew, LockedText(desk.Order!), true);
        if (rows.Any(row => row.State == RowState.Reading))
        {
            var left = draft.Files.Count(file => file.IsReading);
            return (LaserStep.LayOut, $"Đang đọc {left} file.", false);
        }
        if (rows.All(row => row.Row is null))
            return (LaserStep.AddFiles, "Kéo file khách gửi vào đây, nhiều file một lúc cũng được.", true);

        var blocked = rows.Count(row => row.State == RowState.Blocked);
        if (blocked > 0)
            return (LaserStep.ChooseMaterials, $"Còn {blocked} dòng chưa đủ vật liệu, độ dày. Xem dòng tô đỏ.", true);
        var guessed = rows.Count(row => row.Row is { HasGuess: true });
        if (guessed > 0)
        {
            return (LaserStep.ConfirmGuesses,
                $"{guessed} dòng đoán theo tên file, ô tô vàng. Xem lại rồi bấm Đúng hết.", true);
        }
        if (desk.Layout is null)
            return (LaserStep.LayOut, "Xếp chi tiết lên tấm để biết cần mấy tấm.", true);
        if (desk.IsChanged)
        {
            return IsPriced(estimate)
                ? (LaserStep.SaveQuote, "Lưu đơn và mở bản báo giá để in hoặc gửi khách.", true)
                : (LaserStep.SaveQuote, estimate.Notices.First(IsProblem).Text, false);
        }
        return desk.Order!.Status == OrderStatus.InProduction
            ? (LaserStep.MarkCut, "Cắt xong thì bấm để nhập tấm thừa vào kho.", true)
            : (LaserStep.ExportCutting, "Khách chốt rồi thì xuất file cho máy cắt.", true);
    }

    private static string LockedText(Order order) => order.Status switch
    {
        OrderStatus.Cancelled => $"Đơn {order.Number} đã hủy, chỉ xem lại.",
        OrderStatus.Delivered => $"Đơn {order.Number} đã giao, chỉ xem lại.",
        _ => $"Đơn {order.Number} đã cắt, chỉ xem lại. Muốn sửa thì hoàn tác Đã cắt xong.",
    };

    private static List<LaserRowView> Waiting(List<LaserRowView> rows) => rows.Where(row =>
        row.State is RowState.Blocked or RowState.Reading || row.Row is { HasGuess: true }).ToList();

    private static bool IsPriced(LaserEstimate estimate) => !estimate.Notices.Any(IsProblem);

    private static bool IsProblem(Notice notice) => notice.Level == NoticeLevel.Problem;

    private List<Notice> Notices(List<LaserRowView> rows, LaserEstimate estimate)
    {
        var notices = new List<Notice>(AboutFiles(rows));
        notices.AddRange(estimate.Notices);
        notices.AddRange(desk.Layout?.Notices ?? []);
        if (job.SheetCharge == SheetCharge.CustomerSupplied && desk.Layout is not null)
            notices.Add(new Notice(NoticeLevel.Info, "Khách mang tấm đến nên tấm thừa trả lại khách, không nhập kho."));
        if (prices.IsSample && job.Items.Count > 0)
        {
            notices.Add(new Notice(NoticeLevel.Warning,
                "Đang tính theo bảng giá mẫu. Nhập giá của xưởng ở Bảng giá trước khi gửi khách."));
        }
        return Shorten(notices.DistinctBy(notice => notice.Text).OrderByDescending(notice => notice.Level).ToList());
    }

    private IEnumerable<Notice> AboutFiles(List<LaserRowView> rows)
    {
        var unreadable = rows.Count(row => row.State == RowState.Unreadable);
        if (unreadable > 0)
        {
            yield return new Notice(NoticeLevel.Warning,
                $"{unreadable} file không dùng được, không có trong giá. Bấm vào dòng đỏ để xem lý do.");
        }
        var sizes = draft.Files.Count(file => file.SizeDoubt.Length > 0);
        if (sizes > 0)
        {
            yield return new Notice(NoticeLevel.Problem,
                $"{sizes} file có thể sai cỡ, giá sẽ sai theo. Mở Soi file để chọn cỡ đúng.");
        }
        var broken = draft.Files.Count(file => file.Rows.Count > 0
            && file.Doubts.Any(doubt => doubt.Level == NoticeLevel.Problem));
        if (broken > 0)
        {
            yield return new Notice(NoticeLevel.Problem,
                $"{broken} file có nét hở hoặc hình đè nhau, có thể thiếu chi tiết. Mở Soi file để xem chỗ lỗi.");
        }
    }

    private static List<Notice> Shorten(List<Notice> notices) => notices.Count <= MostNotices
        ? notices
        :
        [
            .. notices.Take(MostNotices - 1),
            new Notice(notices[MostNotices - 1].Level, $"Và {notices.Count - MostNotices + 1} điều nữa."),
        ];
}
