using Clipper2Lib;
using VietnamNest.Shop.Importing;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Tests.Importing;

public class FileDoctorTests
{
    [Fact]
    public void Import_BrokenFile_FixesSmallFaultsAndReportsTheRest()
    {
        var drawing = Sample.Import("broken.dxf");
        var report = Sample.Describe(drawing);
        Assert.True(Sample.Truth("broken.dxf", "pieces") == drawing.Pieces.Count, report);
        var area = Sample.Truth("broken.dxf", "area");
        Assert.InRange(drawing.Pieces.Sum(piece => piece.Shape.Area), area * 0.999, area);
        Assert.Equal(Sample.Truth("broken.dxf", "duplicate"), drawing.DuplicateLengthMm, 0);

        var joined = Assert.Single(drawing.Fixes, issue => issue.Kind == IssueKind.Gap);
        Assert.Equal(0.1, joined.SizeMm!.Value, 3);
        Assert.InRange(joined.Y!.Value, 0, 0.1);

        var open = Assert.Single(drawing.Issues, issue => issue is { Kind: IssueKind.Gap, Fixed: false });
        Assert.Equal(NoticeLevel.Problem, open.Level);
        Assert.Equal(1.5, open.SizeMm!.Value, 3);
        Assert.Equal(300, open.X!.Value, 3);

        Assert.Single(drawing.Issues, issue => issue is { Kind: IssueKind.ZeroLength, Fixed: true });
        Assert.Single(drawing.Issues, issue => issue.Kind == IssueKind.TooSmall);
        Assert.Single(drawing.OpenPaths);
    }

    [Fact]
    public void Examine_ReportsHowMuchCuttingTheDoubleLinesCost()
    {
        var once = Square(0, 0, 100);
        var result = FileDoctor.Examine([once, once, Line(20, 0, 50, 0)]);
        Assert.Equal(830, result.CutLengthBeforeMm, 3);
        Assert.Equal(400, result.CutLengthAfterMm, 3);
        Assert.Equal(430, result.DuplicateLengthMm, 3);
        Assert.Single(result.Pieces);
    }

    [Fact]
    public void Examine_DoesNotCallTheFillInsideALineADuplicate()
    {
        var fill = Square(0, 0, 100) with { FromFill = true };
        var result = FileDoctor.Examine([fill, Square(0, 0, 100), Square(200, 0, 10) with { FromFill = true }]);
        Assert.Equal(0, result.DuplicateLengthMm);
        Assert.Equal(440, result.CutLengthBeforeMm, 3);
        Assert.Equal(2, result.Pieces.Count);
    }

    [Theory]
    [InlineData(0.15, true)]
    [InlineData(0.25, false)]
    public void Examine_JoinsOnlyGapsWithinTheLimit(double gap, bool joins)
    {
        var result = FileDoctor.Examine([Line(0, 0, 30, 0), Line(30, 0, 30, 30), Line(30, 30, 0, gap)]);
        Assert.Equal(joins ? 1 : 0, result.Pieces.Count);
        Assert.Equal(joins, result.Issues.Single(issue => issue.Kind == IssueKind.Gap).Fixed);
    }

    [Fact]
    public void Examine_BringsLinesThatRunPastTheirCornerBackToIt()
    {
        var result = FileDoctor.Examine(
            [Line(0, 0, 50.1, 0), Line(50, -0.1, 50, 50), Line(50, 50, 0, 50), Line(0, 50, 0, 0)]);
        var piece = Assert.Single(result.Pieces);
        Assert.Equal(2500, piece.Shape.Area, 3);
        Assert.DoesNotContain(result.Issues, issue => issue.Kind is IssueKind.SelfCrossing or IssueKind.OpenLine);
    }

    [Fact]
    public void Examine_KeepsBothPartsOfASharedEdge()
    {
        var apart = FileDoctor.Examine([Square(0, 0, 20), Square(20, 0, 20)]);
        Assert.Equal(2, apart.Pieces.Count);
        Assert.Equal(20, Assert.Single(apart.Issues, issue => issue.Kind == IssueKind.SharedEdge).SizeMm!.Value, 3);

        // The second part leans on the first and has no line of its own there, on a shorter stretch.
        var leaning = FileDoctor.Examine(
            [Square(0, 0, 20), Line(20, 5, 30, 5), Line(30, 5, 30, 15), Line(30, 15, 20, 15)]);
        Assert.Equal([100, 400], leaning.Pieces.Select(piece => Math.Round(piece.Shape.Area, 3)).Order());
        Assert.DoesNotContain(leaning.Issues, issue => issue.Kind == IssueKind.SplitsPart);
    }

    [Fact]
    public void Examine_KeepsAClosedShapeWhenALooseEndOnlyTouchesIt()
    {
        var result = FileDoctor.Examine([Square(0, 0, 20), Line(20, 10, 40, 10)]);
        Assert.Equal(400, Assert.Single(result.Pieces).Shape.Area, 3);
        Assert.Contains("20.0 mm", Assert.Single(result.Issues, issue => issue.Kind == IssueKind.OpenLine).Text);
    }

    [Fact]
    public void Examine_FindsShapesThatCross()
    {
        var bow = new DrawnPath([new(0, 0), new(20, 20), new(20, 0), new(0, 20)], true);
        var crossing = Assert.Single(FileDoctor.Examine([bow]).Issues, issue => issue.Kind == IssueKind.SelfCrossing);
        Assert.Equal(10, crossing.X!.Value, 6);
        Assert.Equal(10, crossing.Y!.Value, 6);
        Assert.Single(FileDoctor.Examine([Square(0, 0, 20), Square(10, 10, 20)]).Issues,
            issue => issue.Kind == IssueKind.ShapesCross);
    }

    /// <summary>A ring centered on an edge has a corner exactly where it crosses; equal strips share their sides.</summary>
    [Fact]
    public void Examine_FindsShapesThatCrossAtTheirCorners()
    {
        var ring = new DrawnPath([new(25, 10), new(20, 15), new(15, 10), new(20, 5)], true);
        AssertCross(FileDoctor.Examine([Square(0, 0, 20), ring]));
        DrawnPath strip = new([new(10, 0), new(40, 0), new(40, 20), new(10, 20)], true);
        AssertCross(FileDoctor.Examine([Square(0, 0, 20), strip]));

        static void AssertCross(DoctorResult result) =>
            Assert.Single(result.Issues, issue => issue is { Kind: IssueKind.ShapesCross, Level: NoticeLevel.Problem });
    }

    [Fact]
    public void Examine_WarnsOfAShapeAgainstTheInsideOfAnother()
    {
        var result = FileDoctor.Examine([Square(0, 0, 100), Square(0, 0, 40)]);
        var issue = Assert.Single(result.Issues, issue => issue.Kind == IssueKind.SharedEdge);
        Assert.Equal((NoticeLevel.Warning, 80.0), (issue.Level, Math.Round(issue.SizeMm!.Value, 3)));
    }

    [Fact]
    public void Examine_FindsWebsAndSlotsThatBurnAway()
    {
        var web = FileDoctor.Examine([Square(0, 0, 50), Square(0.15, 10, 10)]);
        var burned = web.Issues.Where(issue => issue.Kind == IssueKind.NarrowerThanKerf).ToList();
        Assert.NotEmpty(burned);
        Assert.All(burned, issue => Assert.Equal(0.15, issue.SizeMm!.Value, 6));

        // A slit 0.1 wide reaching into a plate belongs to one outline.
        var slit = new DrawnPath([new(0, 0), new(50, 0), new(50, 50), new(25.1, 50), new(25.1, 20), new(25, 20),
            new(25, 50), new(0, 50)], true);
        Assert.Contains(FileDoctor.Examine([slit]).Issues, issue => issue.Kind == IssueKind.NarrowerThanKerf);
        Assert.DoesNotContain(FileDoctor.Examine([Square(0, 0, 50), Square(0.5, 10, 10)]).Issues,
            issue => issue.Kind == IssueKind.NarrowerThanKerf);
    }

    [Fact]
    public void Examine_ComparesHolesWithTheSheet()
    {
        DrawnPath[] paths = [Square(0, 0, 50), Square(10, 10, 4)];
        Assert.Contains(FileDoctor.Examine(paths, new ImportSettings { ThicknessMm = 6 }).Issues,
            issue => issue.Kind == IssueKind.HoleNarrowerThanSheet);
        Assert.Empty(FileDoctor.Examine(paths, new ImportSettings { ThicknessMm = 3 }).Issues);
    }

    [Fact]
    public void Examine_ThinsACrowdedCurveWithoutMovingIt()
    {
        var points = new PathD(Enumerable.Range(0, 5000)
            .Select(i => new PointD(50 * Math.Cos(Math.Tau * i / 5000), 50 * Math.Sin(Math.Tau * i / 5000))));
        var result = FileDoctor.Examine([new DrawnPath(points, true)]);
        var shape = Assert.Single(result.Pieces).Shape;
        Assert.InRange(shape.Paths[0].Count, 50, 500);
        Assert.InRange(shape.Area, Math.PI * 2500 * 0.9995, Math.PI * 2500 * 1.0005);
        Assert.Single(result.Issues, issue => issue is { Kind: IssueKind.DenseCurve, Fixed: true });
    }

    [Fact]
    public void Examine_NestsHolesAndIslands()
    {
        var result = FileDoctor.Examine([Square(30, 30, 40), Square(0, 0, 100), Square(40, 40, 10)]);
        Assert.Equal([100, 8400], result.Pieces.Select(piece => Math.Round(piece.Shape.Area, 3)).Order());
    }

    [Fact]
    public void Examine_FindsTheFrameRoundTheParts()
    {
        var frame = new DrawnPath([new(0, 0), new(2440, 0), new(2440, 1220), new(0, 1220)], true);
        DrawnPath[] paths = [frame, Square(10, 10, 100), Square(200, 10, 100), Square(30, 30, 10)];
        var found = FileDoctor.Examine(paths);
        Assert.Single(found.Issues, issue => issue.Kind == IssueKind.FrameAroundParts);
        Assert.Equal(2, found.Pieces.Count);
        var without = FileDoctor.Examine(paths, new ImportSettings { RemoveFrame = true });
        Assert.Equal([9900, 10000], without.Pieces.Select(piece => Math.Round(piece.Shape.Area, 3)).Order());
    }

    private static DrawnPath Line(double x1, double y1, double x2, double y2) => new([new(x1, y1), new(x2, y2)], false);

    private static DrawnPath Square(double x, double y, double size) =>
        new([new(x, y), new(x + size, y), new(x + size, y + size), new(x, y + size)], true);
}
