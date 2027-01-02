using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Documents;

/// <summary>One landscape page for each sheet: where every piece lies and what to count when it is cut.</summary>
internal sealed class CuttingSheets(Order order, IReadOnlyList<CutPlan> plans, PriceBook prices)
{
    private const double PageWidth = PaperFlow.PageHeight;
    private const double PageHeight = PaperFlow.PageWidth;
    private const double Side = 12;
    private const double Top = 10;
    private const double Foot = 20;
    private const int ListColumns = 3;
    private const double EntryHeight = 5;

    private sealed record Entry(int Number, CutPart Part, int Count);

    public void Draw(PrintJob job)
    {
        foreach (var plan in plans)
        {
            foreach (var sheet in plan.Sheets)
                DrawSheet(job, plan, sheet);
        }
        if (job.Pages.Count == 0)
            DrawNothingPlanned(job);
    }

    private void DrawSheet(PrintJob job, CutPlan plan, CutSheet sheet)
    {
        var entries = Entries(sheet);
        var listRows = (entries.Count + ListColumns - 1) / ListColumns;
        var page = NewPage(job, sheet);
        var y = DrawHead(page, plan, sheet);
        // The picture gives way to a longer list, but stays large enough to read at the machine.
        var left = PageHeight - Foot - y;
        var pictureHeight = Math.Max(left * 0.68, left - listRows * EntryHeight - 3);
        DrawPicture(page, sheet, entries, new Box(Side, y, PageWidth - 2 * Side, pictureHeight));
        y += pictureHeight + 3;
        for (var from = 0; from < entries.Count;)
        {
            var rows = (int)((PageHeight - Foot - y) / EntryHeight);
            var chunk = entries.Skip(from).Take(rows * ListColumns).ToList();
            DrawEntries(page, chunk, y);
            from += chunk.Count;
            if (from >= entries.Count)
                break;
            page = NewPage(job, sheet);
            page.Text(PrintText.Fit($"{Title(plan, sheet)}: danh sách tiếp", new TextStyle(11, true, Ink.Accent),
                PageWidth - 2 * Side), Side, Top + 5, new TextStyle(11, true, Ink.Accent));
            y = Top + 9;
        }
    }

    private PrintPage NewPage(PrintJob job, CutSheet sheet)
    {
        var page = job.AddPage(PageWidth, PageHeight);
        var y = PageHeight - 13;
        page.Line(Side, y - 4, PageWidth - Side, y - 4, Ink.Rule);
        var dots = new string('.', 30);
        page.Text($"Máy: {dots}     Người cắt: {dots}     Cắt xong lúc: {dots}", Side, y + 1, TextStyle.Body);
        const string caution = "File máy chưa thử trên máy thật: cắt thử trên tấm bỏ trước.";
        page.Text(caution, Side, y + 6, TextStyle.Small);
        page.Text(OrderText.Joined(PrintText.Fit(order.Number, TextStyle.Small, 50), $"Tấm {sheet.Number}"),
            PageWidth - Side, y + 6, TextStyle.Small, TextAnchor.Right);
        return page;
    }

    private string Title(CutPlan plan, CutSheet sheet) =>
        $"{OrderText.MaterialName(plan.MaterialId, prices, plan.Color)}, tấm {sheet.Number}/{plan.Sheets.Count}";

    private double DrawHead(PrintPage page, CutPlan plan, CutSheet sheet)
    {
        var title = new TextStyle(15, true, Ink.Accent);
        var right = PageWidth - Side;
        var width = right - Side;
        page.Text(PrintText.Fit(Title(plan, sheet), title, width * 0.66), Side, Top + 5, title);
        page.Text(PrintText.Fit(OrderText.Joined("Phiếu cắt", order.Number), TextStyle.Strong, width * 0.32), right,
            Top + 3, TextStyle.Strong, TextAnchor.Right);
        page.Text(PrintText.Fit(order.Customer.Name, TextStyle.Small, width * 0.32), right, Top + 7,
            TextStyle.Small, TextAnchor.Right);
        var y = Top + 11;
        page.Text(PrintText.Fit(Summary(plan, sheet), TextStyle.Body, width), Side, y, TextStyle.Body);
        foreach (var missing in sheet == plan.Sheets[0] ? plan.Unplaced : [])
        {
            y += TextStyle.Strong.LineMm;
            var text = $"Chưa xếp được {missing.Quantity} cái {missing.Part.Name}: {missing.Reason}";
            page.Text(PrintText.Fit(text, TextStyle.Strong, width), Side, y,
                TextStyle.Strong with { Color = Ink.Alert });
        }
        return y + 3;
    }

    private string Summary(CutPlan plan, CutSheet sheet)
    {
        var stock = sheet.Stock;
        return OrderText.Joined(
            $"Khổ {OrderText.Size(stock.LengthMm, stock.WidthMm)}",
            stock.OffcutId is null ? "" : $"lấy tấm thừa {stock.Name}",
            $"{sheet.Parts.Count} chi tiết",
            $"{PriceText.Number(sheet.CutLengthMm / 1000, 1)} m cắt",
            $"{sheet.PierceCount} lỗ mồi",
            $"dùng {PriceText.Number(100 * sheet.Usage, 0)}% tấm",
            TimeOf(plan, sheet));
    }

    private string TimeOf(CutPlan plan, CutSheet sheet)
    {
        if (prices.Material(plan.MaterialId) is not { } material
            || CutRateTable.Find(prices, material.Family, material.ThicknessMm) is not { } match
            || CutRateTable.Seconds(match.Rate, sheet.CutLengthMm / 1000, sheet.PierceCount) is not { } seconds)
            return "";
        return $"ước chừng {Math.Ceiling(seconds * prices.MachineTimeFactor / 60)} phút";
    }

    private static List<Entry> Entries(CutSheet sheet) => sheet.Parts.GroupBy(placed => placed.Part.Id)
        .Select((group, i) => new Entry(i + 1, group.First().Part, group.Count())).ToList();

    private static void DrawPicture(PrintPage page, CutSheet sheet, List<Entry> entries, Box box)
    {
        var stock = sheet.Stock;
        var at = Placement.Fit(new Bounds(0, 0, stock.LengthMm, stock.WidthMm), box.Shrink(3));
        var area = new Box(at.PageX(0), at.PageY(stock.WidthMm), stock.LengthMm * at.Scale, stock.WidthMm * at.Scale);
        page.Rectangle(area, Ink.Pale, stock.Outline is null ? Ink.Text : Ink.Rule, 0.3);
        if (stock.Outline is { } outline)
            page.Shape(outline, at, Ink.White, Ink.Text, 0.3);
        foreach (var placed in sheet.Parts)
            page.Shape(placed.OnSheet(), at, Ink.Tint, Ink.Text, 0.18);
        var numbers = entries.ToDictionary(entry => entry.Part.Id,
            entry => (entry.Number, Spot: InnerSpot.Of(entry.Part.Shape)));
        foreach (var placed in sheet.Parts)
        {
            var (number, spot) = numbers[placed.Part.Id];
            var point = placed.Place(new(spot.X, spot.Y));
            DrawNumber(page, number, at.PageX(point.x), at.PageY(point.y), spot.Radius * at.Scale);
        }
        page.Circle(at.PageX(0), at.PageY(0), 1.1, Ink.Alert);
        var isOffSheet = stock.Outline is { } shape && !shape.Contains(0, 0);
        var origin = isOffSheet ? "Gốc 0,0: góc khung bao, ngoài tấm thừa" : "Gốc 0,0";
        page.Text(origin, at.PageX(0) + 1.5, area.Bottom + 2.9, TextStyle.Small);
    }

    private static void DrawNumber(PrintPage page, int number, double x, double y, double room)
    {
        var style = new TextStyle(Math.Clamp(room * 3.2, 5, 11), true, Ink.Accent);
        page.TextAt($"{number}", x, y, style, TextAnchor.Center);
    }

    private static void DrawEntries(PrintPage page, List<Entry> entries, double top)
    {
        const double width = (PageWidth - 2 * Side) / ListColumns;
        var rows = (entries.Count + ListColumns - 1) / ListColumns;
        for (var i = 0; i < entries.Count; i++)
        {
            var (number, part, count) = entries[i];
            var x = Side + i / rows * width;
            var middle = top + (i % rows + 0.5) * EntryHeight;
            page.Rectangle(new Box(x, middle - 1.6, 3.2, 3.2), null, Ink.Text, 0.2);
            page.TextAt($"{number}", x + 10, middle, TextStyle.Strong with { Color = Ink.Accent }, TextAnchor.Right);
            page.TextAt($"{count} ×", x + 21, middle, TextStyle.Strong, TextAnchor.Right);
            var name = PrintText.Fit($"{part.Id}  {part.Name}", TextStyle.Body, width - 25);
            page.TextAt(name, x + 22.5, middle, TextStyle.Body);
        }
    }

    private void DrawNothingPlanned(PrintJob job)
    {
        var page = job.AddPage(PageWidth, PageHeight);
        page.Text(PrintText.Clean($"Đơn {order.Number} chưa xếp tấm nào. Bấm xếp tấm rồi in lại."), Side, Top + 5,
            TextStyle.Strong);
    }
}
