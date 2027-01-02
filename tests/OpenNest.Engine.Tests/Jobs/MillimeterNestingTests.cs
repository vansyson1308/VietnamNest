using System.Diagnostics;
using OpenNest.Engine.BestFit;
using OpenNest.Engine.Jobs;
using OpenNest.Engine.Jobs.Placement;
using OpenNest.Geometry;
using Xunit.Abstractions;

namespace OpenNest.Engine.Tests.Jobs;

/// <summary>A nest in millimeters gets the layout and the speed of the same nest in inches.</summary>
public class MillimeterNestingTests(ITestOutputHelper output)
{
    private const double MillimetersPerInch = 25.4;

    [Theory]
    [InlineData("Default")]
    [InlineData("Irregular")]
    [InlineData("Lattice")]
    public void Solve_PlacesEveryPartWithoutRepeatingTheJobInMillimeters(string name)
    {
        var counted = new CountingEngine(NestingEngineRegistry.Create(name));

        var result = NestPipeline.Run(new MillimeterNesting(counted), name, Request(name, MillimetersPerInch));

        Assert.DoesNotContain(counted.Jobs, job => job.Plates[0].Size.Length > 1000);
        Assert.True(result.IsValid, string.Join("; ", result.Violations));
        Assert.Equal(NestJobStatus.Complete, result.Status);
        Assert.Equal(34, result.Plates.Sum(plate => plate.Parts.Count * plate.Quantity));
        Assert.Equal(1500, result.Plates[0].Stock.Size.Width, 9);
        Assert.All(result.Plates.SelectMany(plate => plate.Parts),
            part => Assert.InRange(part.BoundingBox.Right, 0, 3000 - 10 + 0.001));
    }

    /// <summary>What the search steps cost in each unit. Printed, and bounded for the wrapped solve only.</summary>
    [Fact]
    public void Solve_TakesAboutAsLongAsInInches()
    {
        Time("warm-up", () => Run("Lattice", 1, wrapped: false));
        var inches = Time("inches", () => Run("Lattice", 1, wrapped: false));
        var wrapped = Time("millimeters, solved in inches", () => Run("Lattice", MillimetersPerInch, wrapped: true));
        Time("millimeters as they are", () => Run("Lattice", MillimetersPerInch, wrapped: false));
        Assert.True(wrapped < 3 * inches + TimeSpan.FromSeconds(2), $"{wrapped} against {inches}");
    }

    [Fact]
    public void FillArea_InMillimetersSearchesTheStepsOfInches()
    {
        // Each width is its own, so no fill takes the pairs another has found.
        int Fill(double scale, double width, Units units)
        {
            using var search = BestFitCache.SearchIn(units);
            var plate = new Plate(new Size(1500 / MillimetersPerInch * scale, 3000 / MillimetersPerInch * scale));
            var item = new NestItem { Drawing = Drawing("bracket", 6 * scale, width * scale, 1.5 * scale) };
            return PlateFillService.FillItem("Lattice", plate, item, plate.WorkArea(),
                global::OpenNest.CommonLines.CommonLineUsage.Off, 0, null, CancellationToken.None).Parts.Count;
        }

        var (expected, found) = (0, 0);
        var inches = Time("fill, inches", () => expected = Fill(1, 4, Units.Inches));
        var millimeters = Time("fill, millimeters", () => found = Fill(MillimetersPerInch, 4.001, Units.Millimeters));
        Time("fill, millimeters with the inch step", () => Fill(MillimetersPerInch, 4.002, Units.Inches));

        Assert.InRange(found, expected * 0.97, expected * 1.03);
        Assert.True(millimeters < 3 * inches + TimeSpan.FromSeconds(2), $"{millimeters} against {inches}");
    }

    private static void Run(string name, double scale, bool wrapped)
    {
        var engine = NestingEngineRegistry.Create(name);
        var result = NestPipeline.Run(wrapped ? new MillimeterNesting(engine) : engine, name, Request(name, scale));
        Assert.Equal(NestJobStatus.Complete, result.Status);
    }

    private TimeSpan Time(string what, Action run)
    {
        var clock = Stopwatch.StartNew();
        run();
        output.WriteLine($"{what}: {clock.Elapsed.TotalSeconds:0.00} s");
        return clock.Elapsed;
    }

    private static NestPipelineRequest Request(string name, double scale)
    {
        NestItem Item(string part, double length, double width, double leg, int quantity) =>
            new() { Drawing = Drawing(part, length * scale, width * scale, leg * scale), Quantity = quantity };

        var edge = 10 / MillimetersPerInch * scale;
        return new NestPipelineRequest(name,
            [Item("bracket", 6, 4, 1.5, 20), Item("frame", 14, 9, 2, 8), Item("angle", 20, 5, 1, 6)],
            [new NestPlateStock("sheet", new Size(1500 / MillimetersPerInch * scale, 3000 / MillimetersPerInch * scale),
                null, 3 / MillimetersPerInch * scale, new Spacing(edge, edge, edge, edge))]);
    }

    /// <summary>An L-shaped part: a rectangle with all but its two legs cut away.</summary>
    private static Drawing Drawing(string name, double length, double width, double leg)
    {
        var program = new CNC.Program();
        program.MoveTo(0, 0);
        program.LineTo(length, 0);
        program.LineTo(length, leg);
        program.LineTo(leg, leg);
        program.LineTo(leg, width);
        program.LineTo(0, width);
        program.LineTo(0, 0);
        return new Drawing(name, program);
    }

    private sealed class CountingEngine(INestingEngine inner) : INestingEngine
    {
        public List<NestJob> Jobs { get; } = [];

        public NestJobResult Solve(NestJob job, IProgress<NestJobProgress>? progress = null, CancellationToken token = default)
        {
            Jobs.Add(job);
            return inner.Solve(job, progress, token);
        }
    }
}
