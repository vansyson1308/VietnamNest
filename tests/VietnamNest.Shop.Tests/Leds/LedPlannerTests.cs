using VietnamNest.Shop.Leds;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Signs.Strokes;
using VietnamNest.Shop.Tests.Fonts;
using VietnamNest.Shop.Tests.Signs;
using Xunit.Abstractions;

namespace VietnamNest.Shop.Tests.Leds;

public class LedPlannerTests(ITestOutputHelper output)
{
    private const double Wall = 0.6;

    private static readonly (double Height, double Pitch)[] Sizes =
        [(80, 80), (150, 80), (200, 80), (300, 80), (400, 80), (560, 80), (800, 90), (1200, 120), (2000, 200)];

    [Fact]
    public void Plan_LightsEveryLetterAtEverySizeOrReportsIt()
    {
        foreach (var (name, draw) in SignSamples.Letters)
        {
            foreach (var (height, pitch) in Sizes)
            {
                var shape = draw(height);
                var plan = Plan(shape, pitch);
                output.WriteLine($"{name} {height}: {plan.Layout.Positions.Count} modules, {plan.Dark.Count} dark");
                CheckSpacing(plan.Layout, pitch, $"{name} {height}");
                CheckWalls(shape, plan.Layout, $"{name} {height}");
                if (plan.Dark.Count == 0)
                    CheckLight(shape, plan.Layout, pitch, $"{name} {height}");
                if (name != "*")
                    Assert.True(height < 300 || plan.Dark.Count == 0, $"{name} {height} should light fully");
            }
        }
    }

    [Fact]
    public void Place_LeavesNoCornerFarFromAModule()
    {
        foreach (var (name, draw) in SignSamples.Letters)
        {
            foreach (var (height, pitch) in Sizes.Where(size => size.Height >= 300))
            {
                var shape = draw(height);
                var placed = ModulePlacer.Place(new StrokeMap(shape, LedPlanner.StepFor(pitch)),
                    LedPlanner.FitFor(SignSamples.Led75, pitch, Wall, new LedRules()));
                Assert.Empty(placed.DimTips);
                foreach (var point in Ruler.AlongEdges(shape, 4))
                {
                    var nearest = placed.Modules.Min(module => FromBody(module, point.x, point.y));
                    Assert.True(nearest <= 0.8 * pitch, $"{name} {height}: {point.x:0}, {point.y:0} is {nearest:0.0}");
                }
            }
        }
    }

    [Fact]
    public void Place_TellsOfATipNoModuleReaches()
    {
        // The long tip is too thin for a module from 100 mm on.
        var shape = Region.From([[new(0, 0), new(110, 0), new(110, 30), new(330, 38), new(110, 46), new(0, 46)]]);
        var placed = ModulePlacer.Place(new StrokeMap(shape, LedPlanner.StepFor(80)),
            LedPlanner.FitFor(SignSamples.Led75, 80, Wall, new LedRules()));
        Assert.True(placed.DimTips.Count + placed.DarkPoints.Count > 0);
    }

    [Theory]
    [InlineData(60, 1)]
    [InlineData(100, 1)]
    [InlineData(140, 2)]
    [InlineData(190, 3)]
    public void Plan_AddsRowsAsStrokesWiden(double stroke, int rows)
    {
        var positions = Plan(Region.Rectangle(0, 0, stroke, 1200), 80).Layout.Positions;
        Assert.Equal(rows, positions.Select(position => Math.Round(position.X / 5)).Distinct().Count());
        Assert.All(positions, position => Assert.Equal(1, Math.Abs(Math.Sin(position.Radians)), 3));
    }

    [Fact]
    public void Plan_LaysOneStraightRowInAStraightStroke()
    {
        for (var stroke = 29; stroke <= 100; stroke += 3)
        {
            foreach (var turn in new[] { 0, 0.3, 1.2, Math.PI / 2 })
            {
                var shape = Region.Rectangle(0, 0, 900, stroke).Rotate(turn);
                var positions = Plan(shape, 80).Layout.Positions;
                Assert.InRange(positions.Count, 9, 11);
                Assert.All(positions, position => Assert.True(Math.Abs(Math.Sin(position.Radians - turn)) < 0.04));
                Assert.All(positions, position => Assert.InRange(
                    position.Y * Math.Cos(turn) - position.X * Math.Sin(turn), stroke / 2.0 - 1.5, stroke / 2.0 + 1.5));
            }
        }
    }

    [Fact]
    public void Plan_KeepsTheUsualGapWhereThereIsRoom()
    {
        var shape = SignSamples.E(400);
        foreach (var position in Plan(shape, 80).Layout.Positions)
            Assert.True(CornerDistances(shape, position).Min() >= 7.99);
    }

    [Fact]
    public void Plan_ReportsPiecesTooSmallForAModule()
    {
        var plan = Plan(Region.Circle(0, 0, 25), 80);
        Assert.Empty(plan.Layout.Positions);
        Assert.NotEmpty(plan.Dark);
        Assert.Equal(new[] { 0 }, plan.ModulesInArea);
    }

    [Fact]
    public void Plan_PutsOneModuleInAPieceThatHoldsOne()
    {
        var plan = Plan(Region.Rectangle(0, 0, 110, 40), 80);
        var only = Assert.Single(plan.Layout.Positions);
        Assert.Equal(55, only.X, 0);
        Assert.Equal(20, only.Y, 0);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(260)]
    public void Plan_LightsTheTipsOfAStar(double height)
    {
        var star = SignSamples.Star(height);
        var plan = Plan(star, 80);
        Assert.Empty(plan.Dark);
        Assert.True(plan.Layout.Positions.Count >= 2);
        CheckSides(star, plan.Layout, $"star {height}");
    }

    // A wide, short mark such as the accent of an 800 mm letter: one module in a corner of it is not enough.
    [Fact]
    public void Plan_LightsBothEndsOfAWideAccent()
    {
        var mark = Region.From([[new(0, 150), new(130, 150), new(205, 0), new(125, 0)]]);
        var plan = Plan(mark, 80);
        Assert.Empty(plan.Dark);
        CheckSides(mark, plan.Layout, "accent");
    }

    // The breve of this letter was lit at 375 mm and dark at 400: the first module lay where no second one fits.
    [Theory]
    [InlineData(375)]
    [InlineData(400)]
    [InlineData(425)]
    public void Plan_LightsABreveOnceItIsLargeEnough(double height)
    {
        foreach (var piece in TestFonts.Draw(TestFonts.Regular, 'ă', height).Pieces())
        {
            var plan = Plan(piece, 80);
            Assert.Empty(plan.Dark);
            CheckLight(piece, plan.Layout, 80, $"ă {height}");
        }
    }

    // A letter of 2.1 m with thick and thin strokes: between the middle and the edge a spot was 181 mm from any LED.
    [Fact]
    public void Plan_LeavesNoUntoldDimSpotInAGiantLetter()
    {
        var letter = Region.From([[new(747, 29), new(456, 75), new(433, 127), new(818, 1982), new(1124, 0),
            new(1262, 0), new(2324, 1971), new(1936, 150), new(1893, 83), new(1632, 0), new(2635, 0), new(2644, 29),
            new(2430, 57), new(2398, 99), new(2770, 1934), new(2812, 2006), new(3079, 2100), new(2359, 2100),
            new(1488, 485), new(1256, 2100), new(441, 2100), new(435, 2071), new(720, 2051), new(779, 1968),
            new(374, 120), new(315, 68), new(6, 29), new(0, 0), new(741, 0)]]);
        var fit = LedPlanner.FitFor(SignSamples.Led75, 200, Wall, new LedRules());
        var placement = ModulePlacer.Place(new StrokeMap(letter, LedPlanner.StepFor(200)), fit);
        Assert.Empty(placement.DarkPoints);
        Assert.Empty(placement.DimTips);
        for (var x = letter.MinX; x < letter.MaxX; x += 10)
        {
            for (var y = letter.MinY; y < letter.MaxY; y += 10)
            {
                if (!letter.Contains(x, y) || Ruler.ToEdge(letter, x, y).Distance < 8)
                    continue;
                var nearest = placement.Modules.Min(module => module.DistanceTo(x, y));
                Assert.True(nearest <= 0.8 * 200 + 1, $"{x:0}, {y:0} is {nearest:0.0} mm away");
            }
        }
    }

    [Fact]
    public void Plan_SplitsRunsByLengthAndDistance()
    {
        LedArea Bar(double x) => new(0, Region.Rectangle(x, 0, 60, 2000), Wall);
        var module = SignSamples.Led75 with { MaxPerRun = 10 };
        var near = LedPlanner.Plan([Bar(0), Bar(150)], module, 80, SignSamples.Supplies).Layout;
        Assert.Equal((int)Math.Ceiling(near.Positions.Count / 10.0), near.RunCount);
        Assert.All(near.Positions.GroupBy(position => position.Run), run => Assert.InRange(run.Count(), 1, 10));
        var far = LedPlanner.Plan([Bar(0), Bar(3000)], SignSamples.Led75 with { MaxPerRun = 100 }, 80,
            SignSamples.Supplies).Layout;
        Assert.Equal(2, far.RunCount);
    }

    [Fact]
    public void Plan_CountsWattsWithReserve()
    {
        var layout = Plan(SignSamples.E(600), 80).Layout;
        Assert.Equal(0.72 * layout.Positions.Count, layout.Watts, 6);
        Assert.Equal(0.9 * layout.Positions.Count, layout.DesignWatts, 6);
        var usable = layout.PowerSupplies.Sum(pick =>
            pick.Count * SignSamples.Supplies.Single(supply => supply.Id == pick.PowerSupplyId).UsableWatts);
        Assert.True(usable >= layout.DesignWatts);
    }

    [Theory]
    [InlineData(30, 80)]
    [InlineData(50, 80)]
    [InlineData(100, 100)]
    [InlineData(400, 200)]
    public void PitchFor_FollowsDepthButNeverOverlapsModules(double depth, double pitch) =>
        Assert.Equal(pitch, new LedRules().PitchFor(depth, SignSamples.Led75));

    private static LedPlan Plan(Region shape, double pitch) =>
        LedPlanner.Plan([new LedArea(0, shape, Wall)], SignSamples.Led75, pitch, SignSamples.Supplies);

    private static void CheckLight(Region shape, LedLayout layout, double pitch, string what)
    {
        foreach (var point in Ruler.PointsToLight(shape, pitch, Math.Max(5, shape.Height / 90)))
        {
            var nearest = layout.Positions.Min(position => FromLeds(position, point.x, point.y));
            Assert.True(nearest <= 0.8 * pitch, $"{what}: {point.x:0}, {point.y:0} is {nearest:0.0} mm away");
        }
    }

    private static void CheckSides(Region shape, LedLayout layout, string what)
    {
        for (var x = shape.MinX; x < shape.MaxX; x += 5)
        {
            for (var y = shape.MinY; y < shape.MaxY; y += 5)
            {
                if (!shape.Contains(x, y) || Ruler.ToEdge(shape, x, y).Distance < 20)
                    continue;
                var nearest = layout.Positions.Min(position => FromLeds(position, x, y));
                Assert.True(nearest <= 82, $"{what}: {x:0}, {y:0} is {nearest:0.0} mm away");
            }
        }
    }

    private static void CheckSpacing(LedLayout layout, double pitch, string what)
    {
        var bodies = layout.Positions.Select(Body).ToList();
        for (var i = 0; i < bodies.Count; i++)
        {
            for (var j = 0; j < i; j++)
            {
                var (a, b) = (layout.Positions[i], layout.Positions[j]);
                var apart = Distance(a.X, a.Y, b.X, b.Y);
                Assert.True(apart >= 0.55 * pitch, $"{what}: two modules {apart:0.0} mm apart");
                Assert.True(apart > 80 || bodies[i].Intersect(bodies[j]).IsEmpty, $"{what}: two modules overlap");
            }
        }
    }

    private static void CheckWalls(Region shape, LedLayout layout, string what)
    {
        foreach (var position in layout.Positions)
        {
            Assert.True(shape.Contains(position.X, position.Y), $"{what}: module outside");
            var nearest = CornerDistances(shape, position).Min();
            Assert.True(nearest >= Wall + 0.9, $"{what}: module {nearest:0.00} mm from the outline");
            Assert.Equal(75 * 12, Body(position).Intersect(shape).Area, 0);
        }
    }

    private static IEnumerable<double> CornerDistances(Region shape, LedPosition position) =>
        Ruler.AlongEdges(Body(position), 3).Select(point => Ruler.ToEdge(shape, point.x, point.y).Distance);

    private static Region Body(LedPosition position) =>
        Region.Rectangle(-37.5, -6, 75, 12).Rotate(position.Radians).Move(position.X, position.Y);

    private static double FromBody(OrientedBox module, double x, double y)
    {
        var (sin, cos) = Math.SinCos(module.Radians);
        var along = Math.Abs((x - module.X) * cos + (y - module.Y) * sin) - 37.5;
        var across = Math.Abs((y - module.Y) * cos - (x - module.X) * sin) - 6;
        return Distance(Math.Max(along, 0), Math.Max(across, 0), 0, 0);
    }

    // The three LEDs of a 75 mm module stand 25 mm apart.
    private static double FromLeds(LedPosition position, double x, double y)
    {
        var (sin, cos) = Math.SinCos(position.Radians);
        var along = Math.Clamp((x - position.X) * cos + (y - position.Y) * sin, -25, 25);
        return Distance(position.X + along * cos, position.Y + along * sin, x, y);
    }

    private static double Distance(double ax, double ay, double bx, double by) =>
        Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));
}
