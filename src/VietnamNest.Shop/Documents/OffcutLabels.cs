using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Documents;

/// <summary>Stickers to cut apart and put on leftover pieces.</summary>
internal sealed class OffcutLabels(IReadOnlyList<Offcut> items, PriceBook prices)
{
    private const int Columns = 2;
    private const int Rows = 4;
    private const double Width = PaperFlow.PageWidth / Columns;
    private const double Height = PaperFlow.PageHeight / Rows;
    private const double Padding = 8;
    private const double PictureSize = 32;

    public void Draw(PrintJob job)
    {
        foreach (var sheet in items.Chunk(Columns * Rows))
        {
            var page = job.AddPage(PaperFlow.PageWidth, PaperFlow.PageHeight);
            DrawCutLines(page);
            for (var i = 0; i < sheet.Length; i++)
                DrawLabel(page, sheet[i], new Box(i % Columns * Width, i / Columns * Height, Width, Height));
        }
    }

    private static void DrawCutLines(PrintPage page)
    {
        page.Line(Width, 0, Width, page.Height, Ink.Rule, 0.15, 2, 2);
        for (var row = 1; row < Rows; row++)
            page.Line(0, row * Height, page.Width, row * Height, Ink.Rule, 0.15, 2, 2);
    }

    private void DrawLabel(PrintPage page, Offcut item, Box cell)
    {
        var box = cell.Shrink(Padding);
        var y = DrawLine(page, item.Code, box, box.Y, box.Width, new TextStyle(26, true, Ink.Black));
        var material = OrderText.MaterialName(item.MaterialId, prices, item.Color);
        y = DrawLine(page, material, box, y + 1, box.Width, new TextStyle(11.5, true, Ink.Text));
        var textWidth = box.Width - PictureSize - 3;
        y = DrawLine(page, OrderText.Size(item.Shape.Width, item.Shape.Height), box, y + 1.5, textWidth,
            new TextStyle(11.5, true, Ink.Text));
        var isRectangle = item.Shape.Area > 0.999 * item.Shape.Width * item.Shape.Height;
        var details = new[]
        {
            isRectangle ? "" : "Không vuông, xem hình",
            OrderText.Labeled("Kệ", item.Shelf),
            OrderText.Labeled("Dư từ đơn", item.FromOrder ?? ""),
            OrderText.Labeled("Nhập kho", OrderText.Date(item.CreatedAt)),
        };
        foreach (var detail in details.Where(detail => detail.Length > 0))
            y = DrawLine(page, detail, box, y, textWidth, TextStyle.Body);
        var room = new Box(box.Right - PictureSize, box.Bottom - PictureSize + 2, PictureSize, PictureSize - 2);
        page.Shape(item.Shape, Placement.Fit(Bounds.Of(item.Shape), room), Ink.Tint, Ink.Text, 0.3);
    }

    private static double DrawLine(PrintPage page, string text, Box box, double top, double width, TextStyle style)
    {
        page.Text(PrintText.Fit(text, style, width), box.X, top + style.LineMm * 0.78, style);
        return top + style.LineMm;
    }
}
