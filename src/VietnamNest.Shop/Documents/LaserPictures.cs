using VietnamNest.Shop.Orders;

namespace VietnamNest.Shop.Documents;

/// <summary>Small pictures of the drawings in a cutting order.</summary>
internal static class LaserPictures
{
    private const int PerRow = 5;
    private const int MostRows = 3;
    private const double CellHeight = 33;
    private const double PictureHeight = 21;

    public static void Draw(PaperFlow flow, IReadOnlyList<LaserItem> items)
    {
        var most = PerRow * MostRows;
        var shown = Math.Min(items.Count, most);
        for (var i = 0; i < shown; i += PerRow)
        {
            flow.Need(CellHeight);
            for (var column = 0; column < PerRow && i + column < shown; column++)
                DrawCell(flow, items[i + column], column);
            flow.Gap(CellHeight);
        }
        if (items.Count > shown)
            flow.Paragraph($"và {items.Count - shown} bản vẽ khác.", TextStyle.Small);
        flow.Gap(3);
    }

    private static void DrawCell(PaperFlow flow, LaserItem item, int column)
    {
        var width = flow.Width / PerRow;
        var cell = new Box(flow.Left + column * width, flow.Y, width - 2, PictureHeight);
        flow.Page.Rectangle(cell, Ink.Pale);
        if (!item.Shape.IsEmpty)
        {
            var at = Placement.Fit(Bounds.Of(item.Shape), cell.Shrink(2));
            flow.Page.Shape(item.Shape, at, Ink.Rule, Ink.Accent, 0.2);
        }
        var name = PrintText.Fit(item.Name, TextStyle.Label, cell.Width);
        flow.Page.Text(name, cell.X, cell.Bottom + 3.4, TextStyle.Label);
        var size = $"{OrderText.PartSize(item.Shape)} · {item.Quantity} cái";
        flow.Page.Text(PrintText.Fit(size, TextStyle.Small, cell.Width), cell.X, cell.Bottom + 7, TextStyle.Small);
    }
}
