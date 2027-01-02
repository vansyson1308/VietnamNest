using Clipper2Lib;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs.Strokes;

namespace VietnamNest.Shop.Tests.Signs;

public class StrokeSkeletonTests
{
    // The sharp notch of a heavy slanted M: its two sides were taken for one thin stroke across it.
    [Fact]
    public void Links_NeverJumpOverANotchThinnerThanTheGrid()
    {
        var letter = Region.From([[new(0, 0), new(134, 0), new(197, 142), new(199.5, 149), new(198, 140.1),
            new(173, 0), new(256.5, 190), new(32, 190)]]);
        var map = new StrokeMap(letter);
        foreach (var node in map.Skeleton.Nodes)
        {
            var from = map.Field.PositionOf(node);
            Assert.All(map.Skeleton.LinksOf(node), next => AssertInside(letter, from, map.Field.PositionOf(next)));
        }
    }

    private static void AssertInside(Region letter, PointD from, PointD to)
    {
        for (var share = 0.0; share <= 1; share += 0.02)
        {
            var (x, y) = (from.x + (to.x - from.x) * share, from.y + (to.y - from.y) * share);
            Assert.True(letter.Contains(x, y), $"{x:0.0}, {y:0.0} lies in the notch");
        }
    }
}
