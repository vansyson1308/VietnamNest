using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Tests;

public class RegionTests
{
    [Fact]
    public void Offset_MovesEveryEdgeByTheDistance()
    {
        var square = Region.Rectangle(0, 0, 100, 50);
        var smaller = square.Offset(-0.3, CornerStyle.Sharp);
        Assert.Equal(99.4 * 49.4, smaller.Area, 3);
        var larger = square.Offset(10);
        Assert.Equal(100 * 50 + 2 * 10 * 150 + Math.PI * 100, larger.Area, 0);
    }

    [Fact]
    public void Offset_KeepsRoundCornersWithinTolerance()
    {
        var grown = Region.Rectangle(0, 0, 10, 10).Offset(20);
        foreach (var path in grown.Paths)
        {
            for (var i = 0; i < path.Count; i++)
            {
                var (a, b) = (path[i], path[(i + 1) % path.Count]);
                var (x, y) = ((a.x + b.x) / 2, (a.y + b.y) / 2);
                if (x > 10 && y > 10)
                    Assert.InRange(Math.Sqrt((x - 10) * (x - 10) + (y - 10) * (y - 10)), 20 - 2 * Region.ArcTolerance, 20.001);
            }
        }
    }

    [Fact]
    public void Pieces_KeepEachHoleWithItsOwnOuter()
    {
        var ring = Region.Circle(0, 0, 10).Subtract(Region.Circle(0, 0, 5));
        var dot = Region.Circle(0, 0, 2);
        var pieces = ring.Union(dot).Union(Region.Rectangle(20, 0, 5, 5)).Pieces();
        Assert.Equal(3, pieces.Count);
        Assert.InRange(pieces.Single(p => p.Paths.Count == 2).Area, Math.PI * 75 * 0.998, Math.PI * 75);
    }

    [Fact]
    public void Contains_SkipsHoles()
    {
        var ring = Region.Circle(0, 0, 10).Subtract(Region.Circle(0, 0, 5));
        Assert.True(ring.Contains(7, 0));
        Assert.False(ring.Contains(0, 0));
        Assert.False(ring.Contains(11, 0));
    }

    [Fact]
    public void Mirror_KeepsAreaAndHoles()
    {
        var ring = Region.Rectangle(0, 0, 10, 10).Subtract(Region.Rectangle(2, 2, 3, 3)).Mirror();
        Assert.Equal(91, ring.Area, 3);
        Assert.Equal(-10, ring.MinX, 3);
        Assert.False(ring.Contains(-3, 3));
        Assert.True(ring.Contains(-8, 8));
    }
}
