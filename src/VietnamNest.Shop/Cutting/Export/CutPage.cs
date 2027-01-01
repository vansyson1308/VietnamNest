using Clipper2Lib;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Cutting.Export;

/// <summary>What one file holds: a whole sheet, or one piece on its own.</summary>
internal sealed record CutPage(string FileName, string Title, CutSheet Sheet)
{
    public double Width => Sheet.Stock.LengthMm;
    public double Height => Sheet.Stock.WidthMm;

    public static CutPage OfSheet(string fileName, string title, CutSheet sheet, bool longSideAlongY) =>
        new(fileName, title, longSideAlongY ? Turned(sheet) : sheet);

    /// <summary>One piece as drawn, its lower left corner this far from the origin.</summary>
    public static CutPage OfPart(string fileName, CutPart part, double margin)
    {
        var shape = part.Shape;
        var frame = new SheetStock
        {
            Id = part.Id,
            Name = part.Name,
            MaterialId = part.MaterialId,
            LengthMm = shape.Width + 2 * margin,
            WidthMm = shape.Height + 2 * margin,
        };
        var placed = new PlacedPart(part, margin - shape.MinX, margin - shape.MinY, 0);
        return new CutPage(fileName, part.Name, new CutSheet(1, frame, [placed]));
    }

    private static CutSheet Turned(CutSheet sheet)
    {
        var width = sheet.Stock.WidthMm;
        var stock = sheet.Stock with
        {
            LengthMm = width,
            WidthMm = sheet.Stock.LengthMm,
            Outline = sheet.Stock.Outline?.Rotate(Math.PI / 2).Move(width, 0),
        };
        return sheet with
        {
            Stock = stock,
            Parts = sheet.Parts
                .Select(part => part with { X = width - part.Y, Y = part.X, Radians = part.Radians + Math.PI / 2 })
                .ToList(),
        };
    }
}

/// <summary>One boundary to cut: a path of the piece at its true size, on the sheet.</summary>
internal sealed record CutRing(PlacedPart Part, int Index)
{
    public PathD Path => Part.Part.Shape.Paths[Index];
    public bool IsHole => Clipper.Area(Path) < 0;
}

/// <summary>
/// The order boundaries are cut in: what lies inside a hole before the hole, and a piece's holes before
/// its outer edge, so nothing is cut once it has come loose.
/// </summary>
internal static class CutOrder
{
    // Stands for the pockets a bit closes off, which are not holes of the piece itself.
    private const int Pocket = -1;

    /// <param name="parts">The pieces on one sheet, none overlapping.</param>
    /// <param name="bitRadius">
    /// A mouth a bit this size cannot enter closes, and what lies behind it is cut first.
    /// </param>
    public static IReadOnlyList<CutRing> Of(IReadOnlyList<PlacedPart> parts, double bitRadius = 0)
    {
        var shapes = parts.Select(part => part.OnSheet()).ToList();
        var rings = new List<CutRing>();
        var openings = shapes.Select(shape => OpeningsOf(shape, bitRadius)).ToList();
        var hosts = Enumerable.Range(0, parts.Count).Select(i => HostOf(i, shapes, openings)).ToList();
        foreach (var part in ByDistance(Inside(null, null)))
            Add(part);
        return rings;

        IEnumerable<int> Inside(int? host, int? hole) => Enumerable.Range(0, parts.Count)
            .Where(i => hosts[i]?.Part == host && hosts[i]?.Hole == hole);

        void Add(int part)
        {
            var paths = shapes[part].Paths;
            foreach (var hole in Enumerable.Range(0, paths.Count).Where(i => Clipper.Area(paths[i]) < 0))
            {
                foreach (var inner in ByDistance(Inside(part, hole)))
                    Add(inner);
                rings.Add(new CutRing(parts[part], hole));
            }
            foreach (var inner in ByDistance(Inside(part, Pocket)))
                Add(inner);
            rings.AddRange(Enumerable.Range(0, paths.Count).Where(i => Clipper.Area(paths[i]) > 0)
                .Select(outer => new CutRing(parts[part], outer)));
        }

        List<int> ByDistance(IEnumerable<int> choices)
        {
            var left = choices.ToList();
            var ordered = new List<int>();
            var (x, y) = (0.0, 0.0);
            while (left.Count > 0)
            {
                var next = left.MinBy(i => Square(shapes[i].MinX - x) + Square(shapes[i].MinY - y));
                left.Remove(next);
                ordered.Add(next);
                (x, y) = (shapes[next].MinX, shapes[next].MinY);
            }
            return ordered;
        }
    }

    private static double Square(double value) => value * value;

    /// <summary>The holes of a piece by index, then the pockets a bit would close off.</summary>
    private static List<(int Hole, PathD Path)> OpeningsOf(Region shape, double bitRadius)
    {
        var holes = shape.Paths.Select((path, i) => (Hole: i, Path: path)).Where(hole => Clipper.Area(hole.Path) < 0);
        if (bitRadius <= 0)
            return holes.ToList();
        var outers = Region.From(new PathsD(shape.Paths.Where(path => Clipper.Area(path) > 0)));
        var pockets = outers.Offset(bitRadius).Paths.Where(path => Clipper.Area(path) < 0)
            .Select(path => (Hole: Pocket, Path: path));
        return holes.Concat(pockets).ToList();
    }

    /// <summary>The smallest opening of another piece this one lies in, or null on the open sheet.</summary>
    private static (int Part, int Hole)? HostOf(int part, List<Region> shapes,
        List<List<(int Hole, PathD Path)>> openings)
    {
        var point = shapes[part].Paths[0][0];
        return Enumerable.Range(0, shapes.Count).Where(other => other != part)
            .SelectMany(other => openings[other].Select(opening => (Part: other, opening.Hole, opening.Path)))
            .Where(host => Clipper.PointInPolygon(point, host.Path, Region.Precision) == PointInPolygonResult.IsInside)
            .OrderBy(host => Math.Abs(Clipper.Area(host.Path)))
            .Select(host => ((int, int)?)(host.Part, host.Hole))
            .FirstOrDefault();
    }
}
