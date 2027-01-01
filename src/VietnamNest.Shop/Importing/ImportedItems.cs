using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Importing;

/// <summary>Hands a clean drawing on to a cutting order or to a sign.</summary>
public static class ImportedItems
{
    /// <summary>
    /// One item for each different piece, moved to (0, 0), equal pieces counted together. A mirrored
    /// piece stays an item of its own.
    /// </summary>
    /// <param name="quantity">How many of the whole drawing the customer wants.</param>
    /// <param name="mayTurn">False on sheets with a direction, where a turned piece is a different one.</param>
    public static IReadOnlyList<LaserItem> ToLaserItems(this ImportedDrawing drawing, string materialId,
        int quantity = 1, bool mayTurn = true)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);
        var kinds = new List<(SamePiece First, int Count)>();
        foreach (var piece in drawing.Pieces)
        {
            var index = kinds.FindIndex(kind => kind.First.Matches(piece, mayTurn));
            if (index < 0)
                kinds.Add((new SamePiece(piece), 1));
            else
                kinds[index] = (kinds[index].First, kinds[index].Count + 1);
        }

        var name = Path.GetFileNameWithoutExtension(drawing.FileName);
        return kinds.Select((kind, i) => new LaserItem
        {
            Name = kinds.Count == 1 ? name : $"{name} ({i + 1})",
            Shape = AtOrigin(kind.First.Original, out var marks),
            Marks = marks,
            MaterialId = materialId,
            Quantity = kind.Count * quantity,
            SourceFile = drawing.FileName,
        }).ToList();
    }

    /// <summary>
    /// The drawing as sign artwork with its lowest left point at (0, 0), one entry for each separate
    /// piece from left to right.
    /// </summary>
    /// <param name="heightMm">The height wanted; null keeps the file's own size.</param>
    /// <param name="byColor">
    /// True keeps a shape of one color lying on another as its own piece; false makes it a hole.
    /// </param>
    public static ArtworkFile ToArtwork(this ImportedDrawing drawing, double? heightMm = null, bool byColor = false)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        var shapes = byColor
            ? drawing.Shapes.SelectMany(group => group.Shapes).ToList()
            : drawing.Pieces.Select(piece => piece.Shape).ToList();
        if (shapes.Count == 0)
            return new ArtworkFile(drawing.FileName, [], 0);

        var (left, bottom) = (shapes.Min(shape => shape.MinX), shapes.Min(shape => shape.MinY));
        var height = shapes.Max(shape => shape.MaxY) - bottom;
        var factor = heightMm is > 0 and var wanted ? wanted / height : 1;
        var placed = shapes.Select(shape => shape.Move(-left, -bottom).Scale(factor))
            .OrderBy(shape => shape.MinX).ThenBy(shape => shape.MinY)
            .Select(shape => shape.Paths).ToList();
        return new ArtworkFile(drawing.FileName, placed, height * factor);
    }

    private static Region AtOrigin(ImportedPiece piece, out IReadOnlyList<MarkPath> marks)
    {
        var (left, bottom) = (piece.Shape.MinX, piece.Shape.MinY);
        marks = piece.Marks.Select(mark => mark with
        {
            Points = new PathD(mark.Points.Select(point => new PointD(point.x - left, point.y - bottom))),
        }).ToList();
        return piece.Shape.Move(-left, -bottom);
    }
}

/// <summary>Tells whether other pieces are this one again, moved and perhaps turned.</summary>
internal sealed class SamePiece
{
    private const double SizeMatch = 0.002;
    private const double PlaceMatch = 0.05;
    private const int MostTurns = 32;

    private readonly SegmentGrid grid;
    private readonly List<Piece> sides = [];
    private readonly PointD center;
    private readonly double reach;
    private readonly double area;
    private readonly double perimeter;

    public SamePiece(ImportedPiece piece)
    {
        Original = piece;
        area = piece.Shape.Area;
        perimeter = piece.Shape.Perimeter;
        (center, reach) = Farthest(piece.Shape.Paths);
        foreach (var path in piece.Shape.Paths)
            sides.AddRange(LineCleaner.Sides(new Loop(path, 0, true)));
        foreach (var mark in piece.Marks)
        {
            for (var i = 1; i < mark.Points.Count + (mark.Closed ? 1 : 0); i++)
                sides.Add(new Piece(mark.Points[i - 1], mark.Points[i % mark.Points.Count], 1, true));
        }
        grid = LineCleaner.Grid(sides);
    }

    public ImportedPiece Original { get; }

    public bool Matches(ImportedPiece other, bool mayTurn)
    {
        if (other.Shape.Paths.Count != Original.Shape.Paths.Count || other.Marks.Count != Original.Marks.Count
            || Math.Abs(other.Shape.Area - area) > SizeMatch * area
            || Math.Abs(other.Shape.Perimeter - perimeter) > SizeMatch * perimeter)
            return false;
        var (otherCenter, otherReach) = Farthest(other.Shape.Paths);
        if (Math.Abs(otherReach - reach) > PlaceMatch)
            return false;

        var shift = Affine.Move(center.x, center.y);
        var toOrigin = Affine.Move(-otherCenter.x, -otherCenter.y);
        if (LiesOn(other, shift.After(toOrigin)))
            return true;
        return mayTurn && Turns(other, otherCenter)
            .Any(turn => LiesOn(other, shift.After(Affine.Turn(turn)).After(toOrigin)));
    }

    // The point farthest from the middle must land on a point just as far away.
    private IEnumerable<double> Turns(ImportedPiece other, PointD otherCenter)
    {
        var from = FarPoints(other.Shape.Paths, otherCenter).FirstOrDefault();
        var start = Math.Atan2(from.y - otherCenter.y, from.x - otherCenter.x);
        return FarPoints(Original.Shape.Paths, center).Take(MostTurns)
            .Select(to => Math.Atan2(to.y - center.y, to.x - center.x) - start);
    }

    private IEnumerable<PointD> FarPoints(PathsD paths, PointD middle) =>
        paths.SelectMany(path => path).Where(point => Geo.Distance(point, middle) > reach - PlaceMatch);

    private bool LiesOn(ImportedPiece other, Affine map)
    {
        var near = new List<int>();
        return other.Shape.Paths.All(path => path.All(point => IsNear(map.Apply(point), 0)))
            && other.Marks.All(mark => mark.Points.All(point => IsNear(map.Apply(point), 1)));

        bool IsNear(PointD point, int kind)
        {
            grid.Near(point, point, PlaceMatch, near);
            return near.Any(i => sides[i].Group == kind
                && Geo.DistanceToSegment(point, sides[i].A, sides[i].B) <= PlaceMatch);
        }
    }

    // The center of area does not depend on where an outline starts or how finely a curve is cut up.
    private static (PointD Center, double Reach) Farthest(PathsD paths)
    {
        var (x, y, twice) = (0.0, 0.0, 0.0);
        var origin = paths[0][0];
        foreach (var path in paths)
        {
            for (var i = 0; i < path.Count; i++)
            {
                var (a, b) = (path[i].Minus(origin), path[(i + 1) % path.Count].Minus(origin));
                var cross = Geo.Cross(a, b);
                twice += cross;
                x += (a.x + b.x) * cross;
                y += (a.y + b.y) * cross;
            }
        }
        var center = twice == 0 ? origin : new PointD(origin.x + x / (3 * twice), origin.y + y / (3 * twice));
        return (center, paths.Max(path => path.Max(point => Geo.Distance(point, center))));
    }
}
