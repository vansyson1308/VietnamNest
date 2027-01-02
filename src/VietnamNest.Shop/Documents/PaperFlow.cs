namespace VietnamNest.Shop.Documents;

/// <summary>Stacks blocks down A4 pages and starts another page when one is full.</summary>
internal sealed class PaperFlow
{
    public const double PageWidth = 210;
    public const double PageHeight = 297;
    private const double Side = 15;
    private const double Top = 14;
    private const double Foot = 17;
    private const double RunningHeadHeight = 9;

    private readonly PrintJob job;
    private readonly string runningHead;
    private readonly int firstPage;

    /// <param name="runningHead">Printed at the top of every page but the first.</param>
    public PaperFlow(PrintJob job, string runningHead)
    {
        (this.job, this.runningHead) = (job, runningHead);
        firstPage = job.Pages.Count;
        Page = job.AddPage(PageWidth, PageHeight);
        Y = Top;
    }

    public PrintPage Page { get; private set; }
    public double Y { get; set; }
    public double Left => Side;
    public double Width => PageWidth - 2 * Side;
    public double Right => PageWidth - Side;
    public double Room => PageHeight - Foot - Y;

    /// <summary>The room on a page that holds nothing but its running head.</summary>
    public static double FullRoom => PageHeight - Foot - Top - RunningHeadHeight;

    public void NewPage()
    {
        Page = job.AddPage(PageWidth, PageHeight);
        Page.Text(PrintText.Fit(runningHead, TextStyle.Small, Width), Left, Top + 2.5, TextStyle.Small);
        Page.Line(Left, Top + 4.5, Right, Top + 4.5, Ink.Rule);
        Y = Top + RunningHeadHeight;
    }

    /// <summary>Goes to a new page when a block of this height does not fit on this one.</summary>
    public void Need(double height)
    {
        if (height > Room && Y > Top + RunningHeadHeight)
            NewPage();
    }

    public void Gap(double height) => Y += height;

    public const double SignaturesHeight = 34;

    /// <summary>A heading that stays with what follows it.</summary>
    public void Heading(string text, double roomBelow = 20)
    {
        var style = new TextStyle(10, true, Ink.Accent);
        var lines = PrintText.Wrap(text, style, Width);
        Need(lines.Count * style.LineMm + 3 + roomBelow);
        Y = Page.Paragraph(text, Left, Y, Width, style) + 1.5;
    }

    /// <summary>Text that may run on to the next page.</summary>
    public void Paragraph(string? text, TextStyle style, double indent = 0)
    {
        foreach (var line in PrintText.Wrap(text, style, Width - indent))
        {
            Need(style.LineMm);
            Page.Text(line, Left + indent, Y + style.LineMm * 0.78, style);
            Y += style.LineMm;
        }
    }

    /// <summary>"Nhãn: nội dung" in two columns; an empty value prints nothing.</summary>
    public void Fact(string label, string? value, double labelWidth = 34)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;
        Need(TextStyle.Body.LineMm);
        Page.Text(label, Left, Y + TextStyle.Body.LineMm * 0.78, TextStyle.Body with { Color = Ink.Muted });
        Paragraph(value, TextStyle.Body, labelWidth);
        Gap(0.4);
    }

    /// <summary>Empty boxes to sign in, kept together on one page.</summary>
    public void Signatures(params string[] people)
    {
        const double height = SignaturesHeight;
        Need(height);
        var width = Width / people.Length;
        for (var i = 0; i < people.Length; i++)
        {
            var center = Left + width * (i + 0.5);
            Page.Text(people[i], center, Y + 4, TextStyle.Strong, TextAnchor.Center);
            Page.Text("(Ký, ghi rõ họ tên)", center, Y + 8, TextStyle.Small, TextAnchor.Center);
        }
        Y += height;
    }

    /// <summary>Call last: numbers the pages this flow made.</summary>
    public void Finish(string footer)
    {
        var count = job.Pages.Count - firstPage;
        for (var i = 0; i < count; i++)
        {
            var page = job.Pages[firstPage + i];
            var baseline = PageHeight - 9;
            page.Line(Left, baseline - 4, Right, baseline - 4, Ink.Rule);
            page.Text(PrintText.Fit(footer, TextStyle.Small, Width - 25), Left, baseline, TextStyle.Small);
            page.Text($"Trang {i + 1}/{count}", Right, baseline, TextStyle.Small, TextAnchor.Right);
        }
    }
}
