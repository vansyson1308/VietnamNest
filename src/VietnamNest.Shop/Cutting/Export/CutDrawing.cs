using Clipper2Lib;

namespace VietnamNest.Shop.Cutting.Export;

internal sealed record DrawnPath(PathUse Use, FittedPath Shape);

/// <summary>Everything a drawing file holds, in cutting order, as lines, arcs and circles at true size.</summary>
internal sealed record CutDrawing(double Width, double Height, IReadOnlyList<DrawnPath> Paths)
{
    public static CutDrawing Of(CutPage page, ExportSettings settings)
    {
        var fitted = new Dictionary<(CutPart, int), FittedPath>();
        var marks = settings.IncludeMarks
            ? page.Sheet.Parts.SelectMany(part => part.Part.Marks.Select(mark =>
                new DrawnPath(PathUse.Engrave, ArcFitter.Fit(mark.Points, mark.Closed).Place(part))))
            : [];
        var cuts = CutOrder.Of(page.Sheet.Parts).Select(ring => new DrawnPath(PathUse.Cut, Fit(ring).Place(ring.Part)));
        var edge = settings.IncludeSheetEdge
            ? EdgeOf(page.Sheet.Stock).Select(path => new DrawnPath(PathUse.Guide, ArcFitter.Fit(path, true)))
            : [];
        return new CutDrawing(page.Width, page.Height, [.. marks, .. cuts, .. edge]);

        FittedPath Fit(CutRing ring)
        {
            var key = (ring.Part.Part, ring.Index);
            if (!fitted.TryGetValue(key, out var path))
                fitted[key] = path = ArcFitter.Fit(ring.Path, true);
            return path;
        }
    }

    private static PathsD EdgeOf(SheetStock stock) => stock.Outline?.Paths ??
        [[new(0, 0), new(stock.LengthMm, 0), new(stock.LengthMm, stock.WidthMm), new(0, stock.WidthMm)]];
}
