using Clipper2Lib;

namespace VietnamNest.Shop.Shapes;

/// <summary>How an offset joins at a corner that turns outward.</summary>
public enum CornerStyle
{
    Round,
    Sharp,
}

/// <summary>
/// A flat area in millimeters, Y up: outer boundaries counter-clockwise, holes clockwise,
/// never crossing. Immutable; every operation returns a new region.
/// </summary>
public sealed class Region
{
    /// <summary>Decimal places Clipper keeps, in millimeters.</summary>
    public const int Precision = 4;

    /// <summary>Largest distance between a chord and the round corner it stands for.</summary>
    public const double ArcTolerance = 0.01;

    // A sharp corner longer than this many offsets is cut off square.
    private const double MiterLimit = 4;

    public static Region Empty { get; } = new([]);

    private RectD? bounds;

    private Region(PathsD paths) => Paths = paths;

    /// <summary>The boundaries. Do not change them.</summary>
    public PathsD Paths { get; }

    public bool IsEmpty => Paths.Count == 0;

    /// <summary>Area in square millimeters, holes taken out.</summary>
    public double Area => Clipper.Area(Paths);

    /// <summary>Length of every boundary, holes included: what a cutter travels.</summary>
    public double Perimeter => Paths.Sum(PathLength);

    /// <summary>Left, top, right, bottom in Clipper's naming: top is the smallest Y.</summary>
    public RectD Bounds => bounds ??= Clipper.GetBounds(Paths);

    public double MinX => IsEmpty ? 0 : Bounds.left;
    public double MinY => IsEmpty ? 0 : Bounds.top;
    public double MaxX => IsEmpty ? 0 : Bounds.right;
    public double MaxY => IsEmpty ? 0 : Bounds.bottom;
    public double Width => MaxX - MinX;
    public double Height => MaxY - MinY;

    /// <summary>Builds a region from boundaries of any winding, filled by the given rule.</summary>
    public static Region From(PathsD paths, FillRule rule = FillRule.NonZero)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return new Region(Clipper.Union(paths, [], rule, Precision));
    }

    public static Region Rectangle(double x, double y, double width, double height) =>
        From([[new(x, y), new(x + width, y), new(x + width, y + height), new(x, y + height)]]);

    /// <summary>A circle whose chords stay within <see cref="ArcTolerance"/> of it.</summary>
    public static Region Circle(double x, double y, double radius)
    {
        var steps = Math.Max(12, (int)Math.Ceiling(Math.PI / Math.Acos(1 - Math.Min(1, ArcTolerance / radius))));
        var path = new PathD(steps);
        for (var i = 0; i < steps; i++)
        {
            var (sin, cos) = Math.SinCos(2 * Math.PI * i / steps);
            path.Add(new PointD(x + radius * cos, y + radius * sin));
        }
        return From([path]);
    }

    /// <summary>Grows (positive) or shrinks (negative) the area by a distance measured square to its edge.</summary>
    public Region Offset(double distance, CornerStyle corners = CornerStyle.Round)
    {
        if (distance == 0 || IsEmpty)
            return this;
        var join = corners == CornerStyle.Round ? JoinType.Round : JoinType.Miter;
        return new Region(Clipper.InflatePaths(Paths, distance, join, EndType.Polygon, MiterLimit, Precision,
            ArcTolerance));
    }

    public Region Union(Region other) => new(Clipper.Union(Paths, other.Paths, FillRule.NonZero, Precision));

    public Region Subtract(Region other) =>
        new(Clipper.Difference(Paths, other.Paths, FillRule.NonZero, Precision));

    public Region Intersect(Region other) =>
        new(Clipper.Intersect(Paths, other.Paths, FillRule.NonZero, Precision));

    public static Region UnionAll(IEnumerable<Region> regions)
    {
        var paths = new PathsD();
        foreach (var region in regions)
            paths.AddRange(region.Paths);
        return From(paths);
    }

    public Region Move(double dx, double dy) =>
        dx == 0 && dy == 0 ? this : Map(p => new PointD(p.x + dx, p.y + dy), false);

    public Region Scale(double factor) => factor > 0
        ? Map(p => new PointD(p.x * factor, p.y * factor), false)
        : throw new ArgumentOutOfRangeException(nameof(factor));

    /// <summary>Flips left and right about the Y axis, as a back panel cut from behind.</summary>
    public Region Mirror() => Map(p => new PointD(-p.x, p.y), true);

    /// <summary>Turns counter-clockwise about the origin.</summary>
    public Region Rotate(double radians)
    {
        var (sin, cos) = Math.SinCos(radians);
        return Map(p => new PointD(p.x * cos - p.y * sin, p.x * sin + p.y * cos), false);
    }

    /// <summary>True inside the area or on its edge.</summary>
    public bool Contains(double x, double y)
    {
        var inside = false;
        foreach (var path in Paths)
        {
            var at = Clipper.PointInPolygon(new PointD(x, y), path, Precision);
            if (at == PointInPolygonResult.IsOn)
                return true;
            if (at == PointInPolygonResult.IsInside)
                inside = !inside;
        }
        return inside;
    }

    /// <summary>The separate pieces, each an outer boundary with its own holes, left to right.</summary>
    public IReadOnlyList<Region> Pieces()
    {
        var tree = new PolyTreeD();
        Clipper.BooleanOp(ClipType.Union, Paths, null, tree, FillRule.NonZero, Precision);
        var pieces = new List<Region>();
        Collect(tree);
        return pieces.OrderBy(piece => piece.MinX).ThenBy(piece => piece.MinY).ToList();

        void Collect(PolyPathD node)
        {
            for (var i = 0; i < node.Count; i++)
            {
                var outer = node[i];
                var paths = new PathsD { outer.Polygon! };
                for (var j = 0; j < outer.Count; j++)
                {
                    paths.Add(outer[j].Polygon!);
                    Collect(outer[j]);
                }
                pieces.Add(new Region(paths));
            }
        }
    }

    public static double PathLength(PathD path)
    {
        var length = 0.0;
        for (var i = 0; i < path.Count; i++)
        {
            var a = path[i];
            var b = path[(i + 1) % path.Count];
            length += Math.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y));
        }
        return length;
    }

    private Region Map(Func<PointD, PointD> move, bool flips)
    {
        var paths = new PathsD(Paths.Count);
        foreach (var path in Paths)
        {
            var mapped = new PathD(path.Select(move));
            if (flips)
                mapped.Reverse();
            paths.Add(mapped);
        }
        return new Region(paths);
    }
}
