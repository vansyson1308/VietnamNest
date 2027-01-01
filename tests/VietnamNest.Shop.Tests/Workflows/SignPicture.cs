using System.Globalization;
using System.Text;
using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Workflows;

namespace VietnamNest.Shop.Tests.Workflows;

/// <summary>Draws a worked-out order as one SVG, from the top: each sign, its LEDs, then every sheet.</summary>
internal sealed class SignPicture
{
    private const double Gap = 60;
    private const double Caption = 46;

    private static readonly string[] RunColors = ["#d62728", "#1f77b4", "#2ca02c", "#9467bd", "#ff7f0e", "#17becf"];

    private readonly StringBuilder body = new();
    private double top;
    private double widest = 1;

    public static string Of(JobLayout layout)
    {
        var picture = new SignPicture();
        foreach (var sign in layout.Signs)
            picture.AddSign(sign.Build);
        foreach (var plan in layout.Plans)
        {
            foreach (var sheet in plan.Sheets)
            {
                picture.AddSheet(sheet,
                    layout.Offcuts.Where(piece => IsFrom(piece, sheet)).Select(piece => piece.OnSheet));
            }
        }
        return picture.Finish();
    }

    private static bool IsFrom(OffcutProposal piece, CutSheet sheet) =>
        piece.MaterialId == sheet.Stock.MaterialId && piece.SheetNumber == sheet.Number;

    private void AddSign(SignBuild build)
    {
        var (width, height) = (build.Artwork.WidthMm, build.Artwork.HeightMm);
        Begin($"{build.Spec.Construction.Name}: {width:0} x {height:0} mm, thành {build.ReturnDepthMm:0} mm");
        foreach (var glyph in build.Artwork.Glyphs)
            Fill(glyph.Shape, height, "#c62828", "none");
        End(width, height);
        if (build.Leds is not { Positions.Count: > 0 } leds)
            return;
        Begin($"{leds.Positions.Count} module, bước {leds.PitchMm:0} mm, {leds.RunCount} nhánh, {leds.Watts:0} W");
        foreach (var glyph in build.Artwork.Glyphs)
            Fill(glyph.Shape, height, "#eeeeee", "#555555");
        foreach (var led in leds.Positions)
        {
            var color = RunColors[led.Run % RunColors.Length];
            body.Append($"<path d=\"{Module(led, height)}\" fill=\"{color}\"/>\n");
        }
        End(width, height);
    }

    private static string Module(LedPosition led, double height)
    {
        var (sin, cos) = Math.SinCos(led.Radians);
        var corners = new[] { (-37.5, -6.0), (37.5, -6.0), (37.5, 6.0), (-37.5, 6.0) };
        var points = corners.Select(at => new PointD(
            led.X + at.Item1 * cos - at.Item2 * sin, led.Y + at.Item1 * sin + at.Item2 * cos));
        return Data(new PathD(points), height, true);
    }

    private void AddSheet(CutSheet sheet, IEnumerable<Region> leftovers)
    {
        var height = sheet.Stock.WidthMm;
        Begin($"{sheet.Stock.Name}: tấm {sheet.Number}, dùng {sheet.Usage * 100:0}%");
        Fill(Region.Rectangle(0, 0, sheet.Stock.LengthMm, height), height, "#fafafa", "#000000");
        foreach (var piece in leftovers)
            Fill(piece, height, "#c8e6c9", "#2e7d32");
        foreach (var part in sheet.Parts)
        {
            Fill(part.OnSheet(), height, "#90caf9", "#0d47a1");
            foreach (var mark in part.Part.Marks)
            {
                var line = new PathD(mark.Points.Select(part.Place));
                body.Append($"<path d=\"{Data(line, height, mark.Closed)}\" fill=\"none\" ");
                body.Append("stroke=\"#e65100\" stroke-width=\"1.5\"/>\n");
            }
        }
        End(sheet.Stock.LengthMm, height);
    }

    private void Begin(string caption)
    {
        body.Append(CultureInfo.InvariantCulture,
            $"<text x=\"0\" y=\"{top + 34}\" font-size=\"34\" font-family=\"DejaVu Sans\">{caption}</text>\n");
        body.Append(CultureInfo.InvariantCulture, $"<g transform=\"translate(0,{top + Caption})\">\n");
    }

    private void End(double width, double height)
    {
        body.Append("</g>\n");
        top += height + Caption + Gap;
        widest = Math.Max(widest, width);
    }

    private void Fill(Region region, double height, string fill, string stroke)
    {
        var data = string.Concat(region.Paths.Select(path => Data(path, height, true)));
        body.Append(CultureInfo.InvariantCulture,
            $"<path d=\"{data}\" fill=\"{fill}\" stroke=\"{stroke}\" stroke-width=\"2\" fill-rule=\"evenodd\"/>\n");
    }

    private static string Data(PathD path, double height, bool closed)
    {
        var data = new StringBuilder();
        for (var i = 0; i < path.Count; i++)
        {
            data.Append(CultureInfo.InvariantCulture,
                $"{(i == 0 ? 'M' : 'L')}{path[i].x:0.0} {height - path[i].y:0.0}");
        }
        return data.Append(closed ? "Z" : "").ToString();
    }

    private string Finish() => string.Create(CultureInfo.InvariantCulture,
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"-20 -20 {widest + 40:0} {top + 20:0}\" "
        + $"width=\"1500\" height=\"{1500 * (top + 20) / (widest + 40):0}\">\n{body}</svg>\n");
}
