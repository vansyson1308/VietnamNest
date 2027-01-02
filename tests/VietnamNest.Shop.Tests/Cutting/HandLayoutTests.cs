using OpenNest;
using OpenNest.CNC;
using OpenNest.Geometry;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Cutting.Export;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Tests.Cutting;

public sealed class HandLayoutTests : IDisposable
{
    private readonly FileChecker checker = new();

    public void Dispose() => checker.Dispose();

    /// <summary>10 x 4 with a hole of radius 1 at (3, 2) and a scratched line, in the nest's units.</summary>
    private static Drawing Bracket(string name = "Bản mã")
    {
        var program = new Program();
        program.Codes.Add(new RapidMove(new Vector(4, 2)));
        program.Codes.Add(new ArcMove(new Vector(4, 2), new Vector(3, 2), RotationType.CW));
        program.Codes.Add(new RapidMove(new Vector(6, 2)));
        program.Codes.Add(new LinearMove(new Vector(8, 2)) { Layer = LayerType.Scribe });
        AddPath(program, new(0, 0), new(10, 0), new(10, 4), new(0, 4), new(0, 0));
        return new Drawing(name, program);
    }

    private static void AddPath(Program program, params Vector[] points)
    {
        program.Codes.Add(new RapidMove(points[0]));
        foreach (var point in points.Skip(1))
            program.Codes.Add(new LinearMove(point));
    }

    private static Nest NestWith(Units units, Plate plate)
    {
        var nest = new Nest { Units = units, Thickness = units == Units.Millimeters ? 3 : 0.125 };
        nest.Plates.Add(plate);
        return nest;
    }

    private static Part Placed(Drawing drawing, double x, double y, double degrees = 0)
    {
        var part = new Part(drawing);
        part.Rotate(degrees * Math.PI / 180);
        part.Location = new Vector(x, y);
        return part;
    }

    [Fact]
    public void Read_PutsATurnedPartOfAnInchNestWhereItLies()
    {
        // The sheet's corner is at (-96, -48) in this quadrant.
        var plate = new Plate(48, 96) { Quadrant = 3 };
        plate.Parts.Add(Placed(Bracket(), -90, -40, 90));
        var read = HandLayout.Read(NestWith(Units.Inches, plate), [(3, plate)]);
        Assert.True(read.CanExport, string.Join("\n", read.Notices.Select(notice => notice.Text)));
        var sheet = Assert.Single(read.Sheets);
        Assert.Equal((3, 2438.4, 1219.2), (sheet.Number, sheet.Stock.LengthMm, sheet.Stock.WidthMm));
        var shape = Assert.Single(sheet.Parts).OnSheet();
        Assert.Equal(50.8, shape.MinX, 2);
        Assert.Equal(152.4, shape.MaxX, 2);
        Assert.Equal(203.2, shape.MinY, 2);
        Assert.Equal(457.2, shape.MaxY, 2);
        // The hole's middle is out, a point beside it is in.
        Assert.False(shape.Contains(101.6, 279.4));
        Assert.True(shape.Contains(101.6, 279.4 + 30));
        Assert.Equal(25.4 * 25.4 * (40 - Math.PI), shape.Area, 0);
        var mark = Assert.Single(sheet.Parts[0].Part.Marks);
        Assert.Equal((2, false), (mark.Points.Count, mark.Closed));
    }

    [Theory]
    [InlineData("dxf-laser-kim-loai")]
    [InlineData("dxf-laser-mica")]
    [InlineData("gcode-ncstudio")]
    public void Read_GivesSheetsEveryMachineFileCanBeWrittenFrom(string id)
    {
        var drawing = Bracket();
        var plate = new Plate(300, 200);
        plate.Parts.Add(Placed(drawing, 20, 20));
        plate.Parts.Add(Placed(drawing, 60, 20, 30));
        var nest = NestWith(Units.Millimeters, plate);
        var read = HandLayout.Read(nest, [(1, plate)]);
        var format = MachineFormat.Find(id)!;
        var router = HandLayout.StartingRouter(nest) with { ToolDiameterMm = 1 };
        Assert.Equal(3, router.ThicknessMm);
        var result = CutExporter.ExportSheets(read.Sheets, format,
            new ExportSettings { FileCode = "A12", Router = router }, checker.Folder);
        Assert.True(result.Succeeded, string.Join("\n", result.Notices.Select(notice => notice.Text)));
        checker.Add(Assert.Single(result.Files), format, read.Sheets[0], gap: 5,
            format.NeedsRouterSettings ? router : null);
        checker.AssertPasses();
        if (format.Extension == ".dxf")
            Assert.Contains("CIRCLE", File.ReadAllText(result.Files[0].Path));
    }

    [Fact]
    public void Read_KeepsTheOutlineWithoutLeadInsAfterCuttingWasPlanned()
    {
        var plate = new Plate(300, 200);
        var part = Placed(Bracket(), 20, 20);
        plate.Parts.Add(part);
        part.ApplyLeadIns(new OpenNest.CNC.CuttingStrategy.CuttingParameters
        {
            ExternalLeadIn = new OpenNest.CNC.CuttingStrategy.LineLeadIn { Length = 2, ApproachAngle = 90 },
        }, new Vector(0, 0));
        Assert.True(part.HasManualLeadIns);
        var shape = HandLayout.Read(NestWith(Units.Millimeters, plate), [(1, plate)]).Sheets[0].Parts[0].OnSheet();
        Assert.Equal((20, 20, 30, 24), (shape.MinX, shape.MinY, shape.MaxX, shape.MaxY));
    }

    [Fact]
    public void Read_RefusesAnOpenCutAndSaysWhichPart()
    {
        var program = new Program();
        AddPath(program, new(0, 0), new(10, 0), new(10, 4));
        var plate = new Plate(300, 200);
        plate.Parts.Add(Placed(new Drawing("Thanh hở", program), 20, 20));
        var read = HandLayout.Read(NestWith(Units.Millimeters, plate), [(1, plate)]);
        Assert.False(read.CanExport);
        Assert.Contains(read.Notices, notice => notice.Level == NoticeLevel.Problem && notice.Text.Contains("Thanh hở"));
    }

    [Fact]
    public void Read_RefusesAPartBesideTheSheet()
    {
        var plate = new Plate(300, 200);
        plate.Parts.Add(Placed(Bracket(), 195, 20));
        var read = HandLayout.Read(NestWith(Units.Millimeters, plate), [(1, plate)]);
        Assert.False(read.CanExport);
        Assert.Contains(read.Notices, notice => notice.Text.Contains("ra ngoài tấm"));
    }

    [Fact]
    public void Read_SaysAnEmptyNestHasNothingToExport()
    {
        var plate = new Plate(300, 200);
        var read = HandLayout.Read(NestWith(Units.Millimeters, plate), [(1, plate)]);
        Assert.False(read.CanExport);
        Assert.Single(read.Notices);
    }

    [Fact]
    public void Read_LeavesDisplayOnlyPartsOut()
    {
        var drawing = Bracket();
        var plate = new Plate(300, 200);
        plate.Parts.Add(Placed(drawing, 20, 20));
        var shown = Placed(drawing, 60, 20);
        plate.Parts.Add(shown);
        plate.SetDisplayOnly(shown, true);
        Assert.Single(HandLayout.Read(NestWith(Units.Millimeters, plate), [(1, plate)]).Sheets[0].Parts);
    }
}
