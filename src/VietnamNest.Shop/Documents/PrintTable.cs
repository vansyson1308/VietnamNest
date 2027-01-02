namespace VietnamNest.Shop.Documents;

/// <param name="Width">In millimeters; zero takes what the others leave.</param>
internal sealed record TableColumn(string Title, double Width, TextAnchor Anchor = TextAnchor.Left);

/// <summary>A table that repeats its header on every page and breaks a very tall row between lines.</summary>
internal sealed class PrintTable
{
    private const double Padding = 1.4;
    private const double CellGap = 1.6;

    private readonly PaperFlow flow;
    private readonly IReadOnlyList<TableColumn> columns;
    private readonly double[] widths;
    private readonly TextStyle style;
    private readonly TextStyle head;

    public PrintTable(PaperFlow flow, IReadOnlyList<TableColumn> columns, double points = 8.5)
    {
        (this.flow, this.columns) = (flow, columns);
        style = TextStyle.Body with { Points = points };
        head = new TextStyle(points - 0.7, true, Ink.White);
        var left = flow.Width - columns.Sum(column => column.Width);
        widths = columns.Select(column => column.Width > 0 ? column.Width : left).ToArray();
        flow.Need(HeadHeight + 2 * style.LineMm + 2 * Padding);
        DrawHead();
    }

    private double HeadHeight => HeadLines().Max(lines => lines.Count) * head.LineMm + 2 * Padding;

    /// <param name="boldColumn">The column to print bold, or -1.</param>
    public void Row(IReadOnlyList<string> cells, int boldColumn = -1)
    {
        var styles = columns.Select((_, i) => style with { Bold = i == boldColumn }).ToArray();
        var lines = cells.Select((cell, i) => PrintText.Wrap(cell, styles[i], widths[i] - 2 * CellGap)).ToArray();
        var count = lines.Max(cell => cell.Count);
        var height = HeightOf(count);
        if (height > flow.Room && height <= PaperFlow.FullRoom - HeadHeight)
            Continue();
        for (var from = 0; from < count;)
        {
            var fits = Math.Min(count - from, (int)((flow.Room - 2 * Padding) / style.LineMm));
            if (fits > 0)
            {
                DrawLines(lines, styles, from, fits);
                from += fits;
            }
            if (from < count)
                Continue();
        }
    }

    private double HeightOf(int lineCount) => lineCount * style.LineMm + 2 * Padding;

    private void Continue()
    {
        flow.NewPage();
        DrawHead();
    }

    private IReadOnlyList<string>[] HeadLines() =>
        columns.Select((column, i) => PrintText.Wrap(column.Title, head, widths[i] - 2 * CellGap)).ToArray();

    private void DrawHead()
    {
        flow.Page.Rectangle(new Box(flow.Left, flow.Y, flow.Width, HeadHeight), Ink.Accent);
        var lines = HeadLines();
        var middle = flow.Y + HeadHeight / 2;
        for (var i = 0; i < columns.Count; i++)
        {
            for (var line = 0; line < lines[i].Count; line++)
            {
                var offset = (line - (lines[i].Count - 1) / 2.0) * head.LineMm;
                flow.Page.TextAt(lines[i][line], AnchorX(i), middle + offset, head, columns[i].Anchor);
            }
        }
        flow.Y += HeadHeight;
    }

    private void DrawLines(IReadOnlyList<string>[] cells, TextStyle[] styles, int from, int count)
    {
        for (var i = 0; i < cells.Length; i++)
        {
            for (var line = 0; line < count && from + line < cells[i].Count; line++)
            {
                var baseline = flow.Y + Padding + (line + 0.78) * style.LineMm;
                flow.Page.Text(cells[i][from + line], AnchorX(i), baseline, styles[i], columns[i].Anchor);
            }
        }
        flow.Y += HeightOf(count);
        flow.Page.Line(flow.Left, flow.Y, flow.Right, flow.Y, Ink.Rule, 0.15);
    }

    private double AnchorX(int column)
    {
        var left = flow.Left + widths.Take(column).Sum();
        return columns[column].Anchor switch
        {
            TextAnchor.Left => left + CellGap,
            TextAnchor.Right => left + widths[column] - CellGap,
            _ => left + widths[column] / 2,
        };
    }
}
