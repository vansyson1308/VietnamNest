using Clipper2Lib;
using OpenNest.Reporting;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Documents;

/// <summary>One page, drawn in millimeters from its top left corner.</summary>
internal sealed class PrintPage : IDisposable
{
    public const double MmPerPoint = 25.4 / 72;
    private const double PointsPerMm = 72 / 25.4;

    // On paper, a curve this close to its chords looks round.
    private const double SmoothMm = 0.01;

    private static readonly XPdfFontOptions FontOptions = XPdfFontOptions.UnicodeDefault;

    private readonly XGraphics graphics;

    public PrintPage(PdfPage page, double widthMm, double heightMm)
    {
        page.Width = XUnit.FromPoint(widthMm * PointsPerMm);
        page.Height = XUnit.FromPoint(heightMm * PointsPerMm);
        (Width, Height) = (widthMm, heightMm);
        graphics = XGraphics.FromPdfPage(page);
    }

    public double Width { get; }
    public double Height { get; }

    public void Dispose() => graphics.Dispose();

    /// <summary>One line with its baseline at y. The text must be clean already.</summary>
    public void Text(string text, double x, double y, TextStyle style, TextAnchor anchor = TextAnchor.Left)
    {
        if (text.Length == 0)
            return;
        var left = anchor == TextAnchor.Left
            ? x
            : x - PrintText.Width(text, style) * (anchor == TextAnchor.Center ? 0.5 : 1);
        var state = graphics.Save();
        graphics.TranslateTransform(Points(left), Points(y));
        graphics.ScaleTransform(PrintText.Narrowing, 1);
        var font = new XFont(ReportFonts.Family, style.Points, style.Bold ? XFontStyleEx.Bold : XFontStyleEx.Regular,
            FontOptions);
        graphics.DrawString(text, font, new XSolidBrush(style.Color), 0, 0, XStringFormats.BaseLineLeft);
        graphics.Restore(state);
    }

    /// <summary>One line in the middle of a height, as in a button or a table row.</summary>
    public void TextAt(string text, double x, double middle, TextStyle style, TextAnchor anchor = TextAnchor.Left) =>
        Text(text, x, middle + style.CapitalMm / 2, style, anchor);

    /// <summary>Wrapped text from a top edge down; returns where it ends.</summary>
    public double Paragraph(string? text, double x, double top, double width, TextStyle style,
        TextAnchor anchor = TextAnchor.Left)
    {
        foreach (var line in PrintText.Wrap(text, style, width))
        {
            Text(line, anchor == TextAnchor.Right ? x + width : x, top + style.LineMm * 0.78, style, anchor);
            top += style.LineMm;
        }
        return top;
    }

    public void Line(double x1, double y1, double x2, double y2, XColor color, double thickness = 0.2,
        params double[] dashesMm) =>
        graphics.DrawLine(Pen(color, thickness, dashesMm), Points(x1), Points(y1), Points(x2), Points(y2));

    public void Rectangle(Box box, XColor? fill, XColor? stroke = null, double thickness = 0.2)
    {
        var area = new XRect(Points(box.X), Points(box.Y), Points(box.Width), Points(box.Height));
        if (fill is { } color)
            graphics.DrawRectangle(new XSolidBrush(color), area);
        if (stroke is { } edge)
            graphics.DrawRectangle(Pen(edge, thickness), area);
    }

    public void Circle(double x, double y, double radius, XColor? fill, XColor? stroke = null, double thickness = 0.2)
    {
        var area = new XRect(Points(x - radius), Points(y - radius), Points(2 * radius), Points(2 * radius));
        if (fill is { } color)
            graphics.DrawEllipse(new XSolidBrush(color), area);
        if (stroke is { } edge)
            graphics.DrawEllipse(Pen(edge, thickness), area);
    }

    /// <summary>An area with its holes left open.</summary>
    public void Shape(Region region, Placement at, XColor? fill, XColor? stroke = null, double thickness = 0.2)
    {
        var path = new XGraphicsPath { FillMode = XFillMode.Alternate };
        foreach (var boundary in region.Paths)
        {
            var points = Simplify(boundary, at);
            if (points.Length > 2)
                path.AddPolygon(points);
        }
        if (fill is { } color)
            graphics.DrawPath(new XSolidBrush(color), path);
        if (stroke is { } edge)
            graphics.DrawPath(Pen(edge, thickness), path);
    }

    public void Polyline(IEnumerable<(double X, double Y)> points, XColor color, double thickness = 0.2)
    {
        var line = points.Select(point => new XPoint(Points(point.X), Points(point.Y))).ToArray();
        if (line.Length > 1)
            graphics.DrawLines(Pen(color, thickness), line);
    }

    public void Image(XImage image, Box box) =>
        graphics.DrawImage(image, Points(box.X), Points(box.Y), Points(box.Width), Points(box.Height));

    /// <summary>Draws with everything outside a box cut off.</summary>
    public void Inside(Box box, Action draw)
    {
        var state = graphics.Save();
        graphics.IntersectClip(new XRect(Points(box.X), Points(box.Y), Points(box.Width), Points(box.Height)));
        draw();
        graphics.Restore(state);
    }

    private static XPoint[] Simplify(PathD boundary, Placement at)
    {
        var kept = Clipper.RamerDouglasPeucker(boundary, SmoothMm / at.Scale);
        return kept.Select(point => new XPoint(Points(at.PageX(point.x)), Points(at.PageY(point.y)))).ToArray();
    }

    private static XPen Pen(XColor color, double thicknessMm, params double[] dashesMm)
    {
        var pen = new XPen(color, Points(thicknessMm)) { LineJoin = XLineJoin.Round };
        if (dashesMm.Length > 0)
            pen.DashPattern = dashesMm.Select(dash => dash / thicknessMm).ToArray();
        return pen;
    }

    private static double Points(double mm) => mm * PointsPerMm;
}
