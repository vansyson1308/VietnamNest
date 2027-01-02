using System.Globalization;
using System.Text;

namespace VietnamNest.Shop.Cutting.Export;

/// <summary>Writes an SVG in millimeters with the exact colors of LightBurn's layers 00 to 03.</summary>
internal static class SvgText
{
    public static string Write(CutDrawing drawing)
    {
        var (width, height) = (Number(drawing.Width), Number(drawing.Height));
        var text = new StringBuilder();
        text.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        text.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" version=\"1.1\" width=\"{width}mm\" "
            + $"height=\"{height}mm\" viewBox=\"0 0 {width} {height}\">\n");
        foreach (var path in drawing.Paths)
            text.Append(Element(path, drawing.Height));
        return text.Append("</svg>\n").ToString();
    }

    private static string Element(DrawnPath path, double height)
    {
        var style = $"fill=\"none\" stroke=\"{ColorOf(path.Use)}\" stroke-width=\"0.1\"";
        if (path.Shape.Circle is not { } circle)
            return $"<path d=\"{Data(path.Shape, height)}\" {style}/>\n";
        var center = $"cx=\"{Number(circle.X)}\" cy=\"{Number(height - circle.Y)}\"";
        return $"<circle {center} r=\"{Number(circle.Radius)}\" {style}/>\n";
    }

    private static string ColorOf(PathUse use) => use switch
    {
        PathUse.Cut => "#FF0000",
        PathUse.Engrave => "#0000FF",
        _ => "#00E000",
    };

    private static string Data(FittedPath path, double height)
    {
        var data = new StringBuilder();
        for (var i = 0; i <= path.SegmentCount; i++)
        {
            var vertex = path.Vertices[i % path.Vertices.Count];
            var bulge = i == 0 ? 0 : path.Vertices[i - 1].Bulge;
            var at = $"{Number(vertex.X)} {Number(height - vertex.Y)}";
            data.Append(i == 0 ? $"M{at}" : bulge == 0 ? $" L{at}" : Arc(path.Vertices[i - 1], vertex, at));
        }
        return path.Closed ? data.Append(" Z").ToString() : data.ToString();
    }

    /// <summary>Y runs down in SVG, so a counter-clockwise arc becomes one of sweep 0.</summary>
    private static string Arc(FitVertex from, FitVertex to, string at)
    {
        var radius = Number(ArcGeometry.Of(from, to).Radius);
        return $" A{radius} {radius} 0 {(Math.Abs(from.Bulge) > 1 ? 1 : 0)} {(from.Bulge > 0 ? 0 : 1)} {at}";
    }

    private static string Number(double value)
    {
        var rounded = Math.Round(value, 5);
        return (rounded == 0 ? 0 : rounded).ToString("0.#####", CultureInfo.InvariantCulture);
    }
}
