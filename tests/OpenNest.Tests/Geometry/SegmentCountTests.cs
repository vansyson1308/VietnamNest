using OpenNest.Geometry;

namespace OpenNest.Tests.Geometry;

public class SegmentCountTests
{
    /// <summary>A file can hold any radius; flattening it must not ask for billions of points.</summary>
    [Theory]
    [InlineData(1e25)]
    [InlineData(1e300)]
    [InlineData(double.PositiveInfinity)]
    public void RadiusNoDrawingHas_TakesTheFewestSegments(double radius)
    {
        Assert.Equal(3, new Circle(0, 0, radius).SegmentsForTolerance(0.01));
        Assert.Equal(1, new Arc(0, 0, radius, 0, 1).SegmentsForTolerance(0.01));
    }

    [Fact]
    public void OrdinaryRadius_KeepsToTheTolerance()
    {
        // 2 * acos(1 - 0.01 / 100) is 0.0283 radians, so a full turn takes 222.1 segments.
        Assert.Equal(223, new Circle(0, 0, 100).SegmentsForTolerance(0.01));
        Assert.Equal(112, new Arc(0, 0, 100, 0, System.Math.PI).SegmentsForTolerance(0.01));
    }
}
