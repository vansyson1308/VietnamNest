using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Tests.Cutting;

public class ArcFitterTests
{
    [Fact]
    public void Fit_KeepsARectangleAsFourLines()
    {
        var fitted = ArcFitter.Fit(Region.Rectangle(3, 4, 100, 50).Paths[0], true);
        Assert.Null(fitted.Circle);
        Assert.Equal(4, fitted.SegmentCount);
        Assert.All(fitted.Vertices, vertex => Assert.Equal(0, vertex.Bulge));
        Assert.Contains(fitted.Vertices, vertex => Near(vertex, 103, 54));
        Assert.Contains(fitted.Vertices, vertex => Near(vertex, 3, 4));
    }

    [Theory]
    [InlineData(1.5)]
    [InlineData(25)]
    [InlineData(400)]
    public void Fit_RecognizesACircle(double radius)
    {
        var circle = ArcFitter.Fit(Region.Circle(12, -7, radius).Paths[0], true).Circle;
        Assert.NotNull(circle);
        Assert.Equal(12, circle.Value.X, 2);
        Assert.Equal(-7, circle.Value.Y, 2);
        Assert.Equal(radius, circle.Value.Radius, 2);
    }

    [Fact]
    public void Fit_TurnsRoundCornersIntoOneArcEach()
    {
        var rounded = Region.Rectangle(0, 0, 100, 60).Offset(12);
        var fitted = ArcFitter.Fit(rounded.Paths[0], true);
        Assert.Equal(8, fitted.SegmentCount);
        var arcs = fitted.Vertices.Where(vertex => vertex.Bulge != 0).ToList();
        Assert.Equal(4, arcs.Count);
        // A quarter turn to the left has the bulge tan(90° / 4).
        Assert.All(arcs, arc => Assert.Equal(0.41421, arc.Bulge, 2));
    }

    [Fact]
    public void Fit_TurnsHolesRight()
    {
        var hole = Region.Rectangle(-50, -50, 200, 200).Subtract(Region.Rectangle(0, 0, 60, 60).Offset(10));
        var fitted = ArcFitter.Fit(hole.Paths.Single(path => Clipper.Area(path) < 0), true);
        Assert.Equal(8, fitted.SegmentCount);
        Assert.All(fitted.Vertices, vertex => Assert.True(vertex.Bulge <= 0));
    }

    [Fact]
    public void Fit_KeepsTheCornersOfAStar()
    {
        var star = CutShapes.Star().Paths[0];
        var fitted = ArcFitter.Fit(star, true);
        Assert.Equal(10, fitted.SegmentCount);
        Assert.All(star, corner => Assert.Contains(fitted.Vertices, vertex => Near(vertex, corner.x, corner.y)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Fit_FollowsAFreeCurveWithFewArcs(int ring)
    {
        var path = CutShapes.OvalO().Paths[ring];
        var fitted = ArcFitter.Fit(path, true);
        Assert.InRange(fitted.SegmentCount, 4, path.Count / 4);
        Assert.InRange(Deviation(path, fitted), 0, 0.021);
    }

    [Fact]
    public void Fit_LeavesAnOpenLineOpen()
    {
        var fitted = ArcFitter.Fit([new(0, 0), new(10, 0), new(20, 0), new(20, 30)], false);
        Assert.False(fitted.Closed);
        Assert.Equal(2, fitted.SegmentCount);
    }

    [Fact]
    public void Place_TurnsAndMovesWithoutChangingArcs()
    {
        var part = CutShapes.Part("a", Region.Rectangle(0, 0, 100, 60).Offset(12));
        var place = new PlacedPart(part, 500, 300, Math.PI / 3);
        var fitted = ArcFitter.Fit(part.Shape.Paths[0], true);
        Assert.InRange(Deviation(place.OnSheet().Paths[0], fitted.Place(place)), 0, 0.021);
    }

    /// <summary>Farthest any point of the fitted path lies from the polygon, or a corner of it from the path.</summary>
    private static double Deviation(PathD polygon, FittedPath fitted)
    {
        var points = new List<PointD>();
        for (var i = 0; i < fitted.Vertices.Count; i++)
            points.AddRange(Walk(fitted.Vertices[i], fitted.Vertices[(i + 1) % fitted.Vertices.Count]));
        return Math.Max(points.Max(point => DistanceTo(polygon, point)),
            polygon.Max(point => DistanceTo(points, point)));
    }

    /// <summary>Points on an arc found by halving it: each half's height follows from half the angle.</summary>
    private static IEnumerable<PointD> Walk(FitVertex from, FitVertex to, int depth = 7)
    {
        if (depth == 0)
            return [new PointD(from.X, from.Y)];
        // The bulge is the arc's height over half its chord; its middle lies right of the chord.
        var middleX = (from.X + to.X) / 2 + from.Bulge * (to.Y - from.Y) / 2;
        var middleY = (from.Y + to.Y) / 2 - from.Bulge * (to.X - from.X) / 2;
        var half = Math.Tan(Math.Atan(from.Bulge) / 2);
        var middle = new FitVertex(middleX, middleY, half);
        return Walk(new FitVertex(from.X, from.Y, half), middle, depth - 1).Concat(Walk(middle, to, depth - 1));
    }

    private static double DistanceTo(IReadOnlyList<PointD> path, PointD point)
    {
        var best = double.PositiveInfinity;
        for (var i = 0; i < path.Count; i++)
        {
            var (a, b) = (path[i], path[(i + 1) % path.Count]);
            var (dx, dy) = (b.x - a.x, b.y - a.y);
            var square = dx * dx + dy * dy;
            var along = square == 0 ? 0 : Math.Clamp(((point.x - a.x) * dx + (point.y - a.y) * dy) / square, 0, 1);
            var (offX, offY) = (point.x - a.x - along * dx, point.y - a.y - along * dy);
            best = Math.Min(best, Math.Sqrt(offX * offX + offY * offY));
        }
        return best;
    }

    private static bool Near(FitVertex vertex, double x, double y) =>
        Math.Abs(vertex.X - x) < 1e-3 && Math.Abs(vertex.Y - y) < 1e-3;
}
