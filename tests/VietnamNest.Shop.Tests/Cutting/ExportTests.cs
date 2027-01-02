using System.Globalization;
using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Cutting.Export;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using static VietnamNest.Shop.Tests.Cutting.CutShapes;

namespace VietnamNest.Shop.Tests.Cutting;

[Collection(TimedTests.Name)]
public sealed class ExportTests : IDisposable
{
    private static readonly RouterSettings Router = new() { Zero = RouterZero.SheetTop, ThicknessMm = 3 };

    private readonly FileChecker checker = new();

    public static IEnumerable<object[]> FormatIds => MachineFormat.All.Select(format => new object[] { format.Id });

    public void Dispose() => checker.Dispose();

    /// <summary>An O with an L inside it, a star turned oddly, accents, and marks on the L.</summary>
    private static CutSheet SampleSheet()
    {
        var oval = Part("o", OvalO(300, 400, 40));
        var letter = Part("l", LetterL(150, 90, 30)) with
        {
            Marks =
            [
                new MarkPath([new(10, 10), new(60, 10)], false),
                new MarkPath(Region.Circle(15, 80, 6).Paths[0], true),
                new MarkPath([new(10, 30), new(10, 50), new(20, 60)], false),
            ],
        };
        var disc = Part("disc", LetterO(60, 25));
        return new CutSheet(2, Sheet(900, 600), [
            new PlacedPart(disc, 420, 90, 0),
            new PlacedPart(oval, 180, 250, 0.1),
            new PlacedPart(letter, 140, 180, 0.2),
            new PlacedPart(Part("star", Star()), 600, 300, 1),
            new PlacedPart(Part("accent", Accent()), 450, 400, 2),
            new PlacedPart(letter, 760, 100, Math.PI / 2),
        ]);
    }

    [Theory]
    [MemberData(nameof(FormatIds))]
    public void ExportSheets_WritesWhatTheOutsideReaderExpects(string id)
    {
        var format = MachineFormat.Find(id)!;
        var sheet = SampleSheet();
        var settings = new ExportSettings { FileCode = "Đơn 12", Router = Router };
        var result = CutExporter.ExportSheets([sheet], format, settings, checker.Folder);
        Assert.True(result.Succeeded, string.Join("\n", result.Notices.Select(notice => notice.Text)));
        var file = Assert.Single(result.Files);
        Assert.Equal("DON1T02" + format.Extension, Path.GetFileName(file.Path));
        Assert.Equal("Tấm 2: Mica 3 mm", file.Title);
        Assert.False(format.FieldTested);
        Assert.Contains(result.Notices, notice => notice.Text.Contains("chưa thử trên máy thật"));
        checker.Add(file, format, sheet, gap: 4, format.NeedsRouterSettings ? Router : null, maxSegments: 120);
        checker.AssertPasses();
        Assert.Empty(Directory.GetFiles(checker.Folder, "*.tmp"));
        var note = File.ReadAllText(Path.Combine(checker.Folder, CutExporter.NoteFileName));
        Assert.Contains("CHƯA THỬ TRÊN MÁY THẬT", note);
        Assert.Contains(format.Instructions, note);
        // A G-code file holds nothing but motion; the note beside it speaks for it.
        Assert.Equal(!format.NeedsRouterSettings,
            File.ReadAllText(file.Path).Contains("CHUA THU TREN MAY THAT", StringComparison.Ordinal));
    }

    [Fact]
    public void ExportSheets_StandsUpToANestedSheet()
    {
        CutPart[] parts =
            [Part("o", OvalO(), 4), Part("l", LetterL(), 4), Part("star", Star(), 3), Part("accent", Accent(), 9)];
        var nest = Quick with { ToolDiameterMm = 3.175, PartGapMm = 5, EdgeMarginMm = 15 };
        var plan = SheetNester.Plan(parts, [Sheet(1200, 900)], nest).Single();
        Assert.True(plan.IsComplete);
        var settings = new ExportSettings { Router = Router with { TabsPerPart = 2 } };
        foreach (var id in new[] { "dxf-laser-mica", "svg-lightburn", "gcode-ncstudio" })
        {
            var format = MachineFormat.Find(id)!;
            var result = CutExporter.ExportSheets(plan.Sheets, format, settings, Path.Combine(checker.Folder, id));
            Assert.Equal(plan.Sheets.Count, result.Files.Count);
            foreach (var (file, sheet) in result.Files.Zip(plan.Sheets))
                checker.Add(file, format, sheet, gap: 5, format.NeedsRouterSettings ? settings.Router : null);
        }
        checker.AssertPasses();
    }

    [Theory]
    [InlineData("dxf-laser-mica", "42\r\n", "42\r\n0.3\r\n999\r\n")]
    [InlineData("dxf-laser-mica", "CAT\r\n 62\r\n1", "CAT\r\n 62\r\n2")]
    [InlineData("dxf-laser-mica", "$INSUNITS\r\n 70\r\n4", "$INSUNITS\r\n 70\r\n1")]
    [InlineData("gcode-ncstudio", "G00 Z10.000\r\nM05\r\n", "M05\r\n")]
    [InlineData("gcode-ncstudio", "G00 Z10.000\r\nG00 X", "G00 X")]
    [InlineData("gcode-ncstudio", "M03 S18000", "M03 S18000 (bat dau)")]
    [InlineData("gcode-ncstudio", "Z-3.300", "Z-2.900")]
    [InlineData("svg-lightburn", "viewBox=\"0 0 900", "viewBox=\"0 0 800")]
    public void Checker_RefusesABrokenFile(string id, string right, string wrong)
    {
        var format = MachineFormat.Find(id)!;
        var sheet = SampleSheet();
        var file = CutExporter.ExportSheets([sheet], format, new ExportSettings { Router = Router }, checker.Folder)
            .Files.Single();
        var text = File.ReadAllText(file.Path);
        Assert.Contains(right, text);
        File.WriteAllText(file.Path, text.Replace(right, wrong));
        checker.Add(file, format, sheet, gap: 4, format.NeedsRouterSettings ? Router : null);
        var (passed, report) = checker.Run();
        Assert.False(passed, report);
        Assert.Contains("FAIL", report);
    }

    [Fact]
    public void ExportSheets_TurnsTheLongSideAlongY()
    {
        var sheet = SampleSheet();
        var settings = new ExportSettings
        {
            LongSideAlongY = true,
            Router = Router with { TableXMm = 600, TableYMm = 900, Zero = RouterZero.TableTop, Climb = false },
        };
        // Turning the sheet left and setting it back in the corner takes (x, y) to (600 - y, x).
        var turned = new CutSheet(2, Sheet(600, 900), sheet.Parts.Select(part =>
            new PlacedPart(part.Part, 600 - part.Y, part.X, part.Radians + Math.PI / 2)).ToList());
        foreach (var id in new[] { "gcode-richauto", "dxf-laser-kim-loai" })
        {
            var format = MachineFormat.Find(id)!;
            var file = CutExporter.ExportSheets([sheet], format, settings, checker.Folder).Files.Single();
            checker.Add(file, format, turned, gap: 4, format.NeedsRouterSettings ? settings.Router : null);
        }
        checker.AssertPasses();
    }

    [Fact]
    public void ExportSheets_KeepsMarksForAVBitApart()
    {
        var format = MachineFormat.Find("gcode-mach3")!;
        var settings = new ExportSettings { Router = Router with { Marks = RouterMarks.OwnFile } };
        var sheet = SampleSheet();
        var result = CutExporter.ExportSheets([sheet], format, settings, checker.Folder);
        Assert.Equal(["VNT02K.nc", "VNT02.nc"], result.Files.Select(file => Path.GetFileName(file.Path)));
        Assert.Contains("khắc", result.Files[0].Title);
        Assert.Equal(-0.3, LowestZ(result.Files[0].Path), 3);
        Assert.Equal(-3.3, LowestZ(result.Files[1].Path), 3);
        checker.Add(result.Files[1], format, sheet, gap: 4, settings.Router);
        checker.AssertPasses();
    }

    [Fact]
    public void ExportParts_WritesOneFilePerPiece()
    {
        CutPart[] parts = [Part("o", OvalO()), Part("l", LetterL())];
        foreach (var id in new[] { "dxf-r12", "dxf-r12-net-roi", "gcode-ncstudio" })
        {
            var format = MachineFormat.Find(id)!;
            var settings = new ExportSettings { FileCode = id == "dxf-r12" ? "A" : "B", Router = Router };
            var result = CutExporter.ExportParts(parts, format, settings, checker.Folder);
            Assert.Equal(2, result.Files.Count);
            var margin = format.NeedsRouterSettings ? 3.175 : 0;
            foreach (var (file, part) in result.Files.Zip(parts))
            {
                var shape = part.Shape;
                var frame = Sheet(shape.Width + 2 * margin, shape.Height + 2 * margin);
                var place = new PlacedPart(part, margin - shape.MinX, margin - shape.MinY, 0);
                checker.Add(file, format, new CutSheet(1, frame, [place]),
                    router: format.NeedsRouterSettings ? Router : null);
            }
        }
        checker.AssertPasses();
    }

    [Fact]
    public void ExportSheets_NeverOverwritesUnasked()
    {
        var format = MachineFormat.Find("svg-lightburn")!;
        Directory.CreateDirectory(checker.Folder);
        var path = Path.Combine(checker.Folder, "VNT02.svg");
        File.WriteAllText(path, "của khách");
        var refused = CutExporter.ExportSheets([SampleSheet()], format, new ExportSettings(), checker.Folder);
        Assert.False(refused.Succeeded);
        Assert.Equal(["VNT02.svg"], refused.ExistingFiles);
        Assert.Contains("Chọn ghi đè", refused.Notices.Single().Text);
        Assert.Equal("của khách", File.ReadAllText(path));
        var replaced = CutExporter.ExportSheets([SampleSheet()], format, new ExportSettings { Overwrite = true },
            checker.Folder);
        Assert.True(replaced.Succeeded);
        Assert.StartsWith("<?xml", File.ReadAllText(path));
    }

    [Fact]
    public void ExportSheets_SaysWhenTheFolderCannotBeWritten()
    {
        Directory.CreateDirectory(checker.Folder);
        var file = Path.Combine(checker.Folder, "not-a-folder");
        File.WriteAllText(file, "");
        var result = CutExporter.ExportSheets([SampleSheet()], MachineFormat.All[0], new ExportSettings(), file);
        Assert.Equal(NoticeLevel.Problem, Assert.Single(result.Notices).Level);
        Assert.Contains("Không ghi được", result.Notices[0].Text);
    }

    [Fact]
    public void ExportSheets_RefusesWhatTheRouterWouldSpoil()
    {
        var format = MachineFormat.Find("gcode-ncstudio")!;
        var square = Part("s", Region.Rectangle(0, 0, 100, 100));
        var close = new CutSheet(1, Sheet(400, 200),
            [new PlacedPart(square, 20, 20, 0), new PlacedPart(square, 122, 20, 0)]);
        AssertRefused(close, Router, "nhỏ hơn dao");
        AssertRefused(SampleSheet(), Router with { TableXMm = 600, TableYMm = 900 }, "trục Y");
        AssertRefused(SampleSheet(), Router with { DepthPerPassMm = 0 }, "lớn hơn 0");
        AssertRefused(SampleSheet(), null, "gốc Z");
        var onTop = new CutSheet(1, Sheet(400, 200),
            [new PlacedPart(square, 20, 20, 0), new PlacedPart(square, 60, 20, 0)]);
        AssertRefused(onTop, Router, "chồng nhau");
        Assert.False(Directory.Exists(checker.Folder));

        void AssertRefused(CutSheet sheet, RouterSettings? router, string reason)
        {
            var settings = new ExportSettings { Router = router };
            var result = CutExporter.ExportSheets([sheet], format, settings, checker.Folder);
            Assert.Empty(result.Files);
            var problems = result.Notices.Where(notice => notice.Level == NoticeLevel.Problem);
            Assert.Contains(problems, notice => notice.Text.Contains(reason));
        }
    }

    [Fact]
    public void ExportSheets_TellsWhatTheBitCannotReach()
    {
        var holed = Region.Rectangle(0, 0, 200, 100).Subtract(Region.Circle(30, 50, 1))
            .Subtract(Region.Rectangle(80, 40, 60, 2)).Subtract(Region.Rectangle(150, 30, 30, 30));
        var slotted = Region.Rectangle(0, 0, 100, 100).Subtract(Region.Rectangle(49, 50, 2, 60));
        var sheet = new CutSheet(1, Sheet(600, 300),
            [new PlacedPart(Part("lỗ", holed), 20, 20, 0), new PlacedPart(Part("khe", slotted), 300, 20, 0)]);
        var result = CutExporter.ExportSheets([sheet], MachineFormat.Find("gcode-ncstudio")!,
            new ExportSettings { Router = Router }, checker.Folder);
        var texts = result.Notices.Select(notice => notice.Text).ToList();
        Assert.Contains(texts, text => text.StartsWith("Lỗ nhỏ hơn dao 3.175 mm") && text.Contains("Chi tiết lỗ (2)"));
        Assert.Contains(texts, text => text.StartsWith("Khe hẹp hơn dao") && text.Contains("Chi tiết khe (1)"));
        Assert.Contains(texts, text => text.StartsWith("Góc trong bị bo") && text.Contains("Chi tiết lỗ (4)"));
    }

    [Fact]
    public void ExportSheets_TellsOfPiecesWithoutTabsAndOfPocketsTheBitCannotEnter()
    {
        // A mouth of 2 mm opens into a pocket of 8 × 8 mm.
        var pocketed = Region.Rectangle(0, 0, 100, 100).Subtract(Region.Rectangle(46, 50, 8, 8))
            .Subtract(Region.Rectangle(49, 50, 2, 60));
        var sheet = new CutSheet(1, Sheet(600, 300),
            [new PlacedPart(Part("dấu", Region.Rectangle(0, 0, 4, 4)), 20, 20, 0),
            new PlacedPart(Part("móc", pocketed), 300, 20, 0)]);
        Assert.Contains(NoticesWith(2), text => text.StartsWith("Chi tiết quá nhỏ, không có mấu giữ")
            && text.Contains("Chi tiết dấu (1)") && !text.Contains("móc"));
        Assert.Contains(NoticesWith(2), text => text.StartsWith("Khe hẹp hơn dao") && text.Contains("Chi tiết móc"));
        Assert.DoesNotContain(NoticesWith(0), text => text.Contains("mấu giữ"));

        List<string> NoticesWith(int tabs)
        {
            var folder = Path.Combine(checker.Folder, $"{tabs}-{Guid.NewGuid()}");
            var settings = new ExportSettings { Router = Router with { TabsPerPart = tabs } };
            var result = CutExporter.ExportSheets([sheet], MachineFormat.Find("gcode-ncstudio")!, settings, folder);
            return result.Notices.Select(notice => notice.Text).ToList();
        }
    }

    [Fact]
    public void Dxf_OpensInAnotherReader()
    {
        var sheet = SampleSheet();
        var result = CutExporter.ExportSheets([sheet], MachineFormat.Find("dxf-laser-mica")!, new ExportSettings(),
            checker.Folder);
        using var stream = File.OpenRead(result.Files[0].Path);
        using var reader = new ACadSharp.IO.DxfReader(stream);
        var document = reader.Read();
        Assert.Equal(ACadSharp.Types.Units.UnitsType.Millimeters, document.Header.InsUnits);
        var circles = document.Entities.OfType<ACadSharp.Entities.Circle>().ToList();
        Assert.Equal([6, 6, 35, 60], circles.Select(circle => Math.Round(circle.Radius, 1)).Order());
        Assert.Contains(circles, circle => circle.Layer.Name == "CAT" && Math.Abs(circle.Center.X - 420) < 0.01
            && Math.Abs(circle.Center.Y - 90) < 0.01);
        var outlines = document.Entities.OfType<ACadSharp.Entities.LwPolyline>().ToList();
        Assert.Equal(6, outlines.Count(line => line.Layer.Name == "CAT"));
        Assert.Equal(2, outlines.Count(line => line.Layer.Name == "KHAC"));
        Assert.Equal(2, document.Entities.OfType<ACadSharp.Entities.Line>().Count());
    }

    [Fact]
    public void ExportSheets_IsTheSameUnderVietnameseNumbers()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var expected = WriteAll();
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("vi-VN");
            Assert.Equal(expected, WriteAll());
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }

        List<string> WriteAll() => MachineFormat.All.Select(format =>
        {
            var settings = new ExportSettings { Router = Router, Overwrite = true };
            var result = CutExporter.ExportSheets([SampleSheet()], format, settings, checker.Folder);
            return File.ReadAllText(result.Files.Single().Path);
        }).ToList();
    }

    [Fact]
    public void Formats_HaveTheirOwnIdsAndNames()
    {
        Assert.Equal(MachineFormat.All.Count, MachineFormat.All.Select(format => format.Id).Distinct().Count());
        Assert.Equal(MachineFormat.All.Count, MachineFormat.All.Select(format => format.Name).Distinct().Count());
        Assert.Null(MachineFormat.Find("rd"));
    }

    [Fact]
    public void CutOrder_CutsWhatLiesInAPocketTheBitClosesFirst()
    {
        // A box with a 2 mm mouth: a 3.175 mm bit never opens it, so its inside comes loose as one piece.
        var box = Region.Rectangle(0, 0, 200, 200).Subtract(Region.Rectangle(30, 30, 140, 140))
            .Subtract(Region.Rectangle(160, 99, 50, 2));
        var sheet = new CutSheet(1, Sheet(400, 300),
            [new PlacedPart(Part("box", box), 20, 20, 0), new PlacedPart(Part("star", Star(50)), 120, 120, 0)]);
        var format = MachineFormat.Find("gcode-ncstudio")!;
        var file = CutExporter.ExportSheets([sheet], format, new ExportSettings { Router = Router }, checker.Folder)
            .Files.Single();
        checker.Add(file, format, sheet, gap: 4, Router);
        checker.AssertPasses();
    }

    private static double LowestZ(string path) => File.ReadLines(path)
        .SelectMany(line => line.Split(' ')).Where(word => word.StartsWith('Z'))
        .Min(word => double.Parse(word[1..], CultureInfo.InvariantCulture));
}
