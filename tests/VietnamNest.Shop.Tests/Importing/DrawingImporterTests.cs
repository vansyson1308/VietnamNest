using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using ACadSharp;
using ACadSharp.IO;
using OpenNest.IO;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Importing;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Tests.Importing;

[Collection(TimedTests.Name)]
public class DrawingImporterTests
{
    [Theory]
    [InlineData("mặt bích inox304 3mm x10.dxf")]
    [InlineData("old.dxf")]
    [InlineData("r12.dxf")]
    [InlineData("blocks.dxf")]
    [InlineData("curves.dxf")]
    [InlineData("hatches.dxf")]
    [InlineData("layers.dxf")]
    [InlineData("shapes.svg")]
    [InlineData("pixels.svg")]
    [InlineData("plain.pdf")]
    [InlineData("packed.pdf")]
    public void Import_MeasuresWhatTheGeneratorMeasured(string name)
    {
        var drawing = Sample.Import(name);
        var truth = Sample.Truth(name);
        var report = Sample.Describe(drawing);
        Assert.True(truth.GetProperty("pieces").GetInt32() == drawing.Pieces.Count, report);
        Assert.True(truth.GetProperty("holes").GetInt32() == drawing.Pieces.Sum(p => p.Shape.Paths.Count - 1), report);
        AssertClose(truth.GetProperty("area").GetDouble(), AreaOf(drawing), 0.001, report);
        AssertClose(truth.GetProperty("length").GetDouble(), drawing.CutLengthAfterMm, 0.001, report);
        Assert.True(drawing.OpenPaths.Count == 0, report);
    }

    [Fact]
    public void Import_KeepsPlaceAndSize()
    {
        var drawing = Sample.Import("mặt bích inox304 3mm x10.dxf");
        Assert.Equal(100, drawing.WidthMm, 2);
        Assert.Equal(60, drawing.HeightMm, 2);
        Assert.Equal(10, drawing.BoundsMm.left, 2);
        Assert.Equal(20, drawing.BoundsMm.top, 2);
        Assert.Null(drawing.Units.SuggestedFactor);
        Assert.Null(Sample.Import("old.dxf").Units.SuggestedFactor);
    }

    [Theory]
    [InlineData("blocks.dxf", ACadVersion.AC1018)]
    [InlineData("blocks.dxf", ACadVersion.AC1024)]
    [InlineData("blocks.dxf", ACadVersion.AC1032)]
    [InlineData("curves.dxf", ACadVersion.AC1015)]
    [InlineData("curves.dxf", ACadVersion.AC1018)]
    [InlineData("curves.dxf", ACadVersion.AC1032)]
    public void Import_Dwg_MeasuresTheSameAsTheDxf(string name, ACadVersion version)
    {
        using var file = new TempFile(".dwg", []);
        using (var reader = new DxfReader(Sample.PathOf(name)))
        {
            var document = reader.Read();
            document.CreateDefaults();
            document.Header.Version = version;
            using var writer = new DwgWriter(file.Path, document);
            writer.Write();
        }

        var drawing = DrawingImporter.Import(file.Path);
        var report = Sample.Describe(drawing);
        Assert.True(Sample.Truth(name, "pieces") == drawing.Pieces.Count, report);
        AssertClose(Sample.Truth(name, "area"), AreaOf(drawing), 0.001, report);
        Assert.Equal(version == ACadVersion.AC1015, drawing.Notices.Any(notice => notice.Text.Contains("bản 2000")));
    }

    [Fact]
    public void Import_SaysWhichLayersItLeftOut()
    {
        var drawing = Sample.Import("blocks.dxf");
        var notice = Assert.Single(drawing.Notices, notice => notice.Text.Contains("lớp đang tắt"));
        Assert.Contains("TAT", notice.Text);
        Assert.Contains("DONG", notice.Text);
        Assert.Equal("CAT", Assert.Single(drawing.Shapes).Layer);
    }

    [Fact]
    public void Import_R12_KeepsItsLayers()
    {
        var drawing = Sample.Import("r12.dxf");
        Assert.Equal("#FF0000", drawing.Shapes.Single(group => group.Layer == "CAT").Color);
        Assert.Equal(PathUse.Engrave, drawing.Shapes.Single(group => group.Layer == "KHAC").Use);
        Assert.Contains(drawing.Notices, notice => notice.Text.Contains("TAT"));
        Assert.Equal(1, drawing.Pieces.Sum(piece => piece.Marks.Count));
    }

    [Fact]
    public void Import_TellsCutFromEngravingAndHelpLines()
    {
        var drawing = Sample.Import("layers.dxf");
        Assert.Equal(PathUse.Engrave, drawing.Shapes.Single(group => group.Layer == "KHAC").Use);
        Assert.Equal(PathUse.Guide, drawing.Shapes.Single(group => group.Layer == "Đường chấn").Use);
        Assert.Equal(PathUse.Guide, drawing.Shapes.Single(group => group.IsDashed).Use);
        Assert.Single(drawing.Marks);
        Assert.Single(Assert.Single(drawing.Pieces).Marks);
    }

    [Fact]
    public void Import_UsesTheChoiceMadeForALayer()
    {
        var key = Sample.Import("layers.dxf").Shapes.Single(group => group.Layer == "Đường chấn").Key;
        var settings = new ImportSettings { Uses = new Dictionary<string, PathUse> { [key] = PathUse.Cut } };
        var drawing = Sample.Import("layers.dxf", settings);
        Assert.Equal(2, drawing.Pieces.Count);
        Assert.Contains(drawing.Issues, issue => issue.Kind == IssueKind.SplitsPart);
    }

    [Theory]
    [InlineData("scale.dxf")]
    [InlineData("pixels.svg")]
    [InlineData("plain.pdf")]
    [InlineData("packed.pdf")]
    public void Import_NamesTextThatWasNotConverted(string name)
    {
        var notice = Assert.Single(Sample.Import(name).Notices, notice => notice.Text.Contains("chưa chuyển"));
        Assert.Equal(NoticeLevel.Warning, notice.Level);
        foreach (var text in Sample.Truth(name).GetProperty("texts").EnumerateArray())
            Assert.Contains($"\"{text.GetString()}\"", notice.Text);
    }

    [Fact]
    public void Import_Pdf_ReportsPicturesAndHiddenLayers()
    {
        var drawing = Sample.Import("packed.pdf");
        Assert.Contains(drawing.Notices, notice => notice.Text.Contains("1 ảnh"));
        Assert.Contains(drawing.Notices, notice => notice.Text.Contains("Ghi chu"));
        Assert.Contains(drawing.Shapes, group => group is { Layer: "Vien", Color: "#FF0000" });
        Assert.Contains(drawing.Shapes, group => group is { Layer: "", Color: "#0000FF" });
    }

    [Theory]
    [InlineData("inch.dxf")]
    [InlineData("template.dxf")]
    [InlineData("points.dxf")]
    [InlineData("scale.dxf")]
    [InlineData("dimensions.dxf")]
    public void Import_SuggestsTheRightSizeAndChangesNothing(string name)
    {
        var drawing = Sample.Import(name);
        var suggested = Sample.Truth(name).GetProperty("suggested");
        Assert.Equal(1, drawing.Units.MmPerUnit);
        if (suggested.ValueKind == JsonValueKind.Null)
        {
            Assert.Null(drawing.Units.SuggestedFactor);
            Assert.DoesNotContain(drawing.Issues, issue => issue.Kind == IssueKind.WrongSize);
            return;
        }
        Assert.Equal(suggested.GetDouble(), drawing.Units.SuggestedFactor!.Value, 6);
        Assert.Contains(drawing.Issues, issue => issue is { Kind: IssueKind.WrongSize, Fixed: false });
    }

    [Fact]
    public void Import_AppliesAChosenScale()
    {
        var drawing = Sample.Import("inch.dxf", new ImportSettings { MmPerUnit = 25.4 });
        Assert.Equal(120, drawing.WidthMm, 3);
        Assert.Null(drawing.Units.SuggestedFactor);
        Assert.Equal(1220, Sample.Import("scale.dxf", new ImportSettings { Scale = 10 }).HeightMm, 3);
    }

    [Fact]
    public void Import_WritesNumbersWithAPointOnAVietnameseWindows()
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("vi-VN");
        try
        {
            var drawing = Sample.Import("broken.dxf");
            Assert.Contains(drawing.Issues, issue => issue.Text.Contains("1.50 mm"));
            Assert.Equal(7, drawing.Pieces.Count);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData(".dxf", "", "rỗng")]
    [InlineData(".dxf", "not a drawing at all", "hỏng")]
    [InlineData(".svg", "<svg><path d='M0 0", "hỏng")]
    [InlineData(".svg", "<html/>", "không phải SVG")]
    [InlineData(".pdf", "%PDF-1.4\nnothing here", "hỏng")]
    [InlineData(".cdr", "RIFF1234CDRD", "Ctrl+Q")]
    [InlineData(".eps", "%!PS-Adobe-3.0 EPSF-3.0", "EPS")]
    [InlineData(".ai", "%!PS-Adobe-3.0\n%%Creator: Adobe Illustrator(R) 8.0", "AI đời cũ")]
    [InlineData(".png", "\u0089PNG", "ảnh")]
    [InlineData(".docx", "PK", "Không đọc được loại file này")]
    public void Import_ExplainsAFileItCannotRead(string extension, string content, string expected)
    {
        using var file = new TempFile(extension, Encoding.Latin1.GetBytes(content));
        var drawing = DrawingImporter.Import(file.Path);
        Assert.True(drawing.Failed);
        var notice = Assert.Single(drawing.Notices);
        Assert.Equal(NoticeLevel.Problem, notice.Level);
        Assert.Contains(expected, notice.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("blocks.dxf")]
    [InlineData("plain.pdf")]
    [InlineData("packed.pdf")]
    [InlineData("shapes.svg")]
    public void Import_SurvivesAFileCutOffAnywhere(string name)
    {
        var whole = File.ReadAllBytes(Sample.PathOf(name));
        for (var part = 1; part < 20; part++)
        {
            using var file = new TempFile(Path.GetExtension(name), whole[..(whole.Length * part / 20)]);
            var drawing = DrawingImporter.Import(file.Path);
            Assert.True(drawing.Failed || drawing.Pieces.Count > 0 || drawing.Notices.Count > 0);
        }
    }

    [Fact]
    public void Import_MissingFile_SaysSo()
    {
        var drawing = DrawingImporter.Import(Path.Combine(Path.GetTempPath(), "không có.dxf"));
        Assert.Contains("Không tìm thấy", Assert.Single(drawing.Notices).Text);
    }

    [Fact]
    public void Import_StopsAtItsLimits()
    {
        var limits = new ImportLimits { MaxPaths = 3 };
        var drawing = DrawingImporter.Import(Sample.PathOf("blocks.dxf"), new ImportSettings { Limits = limits });
        Assert.True(drawing.Failed);
        Assert.Contains("quá nhiều", drawing.Notices[0].Text);

        limits = new ImportLimits { MaxFileBytes = 1000 };
        drawing = DrawingImporter.Import(Sample.PathOf("blocks.dxf"), new ImportSettings { Limits = limits });
        Assert.Contains("quá giới hạn", Assert.Single(drawing.Notices).Text);
    }

    [Fact]
    public void Import_Svg_StopsAtGroupsThatHoldThemselvesAndDeepOnes()
    {
        const string start = "<svg xmlns='http://www.w3.org/2000/svg' width='10mm' height='10mm' viewBox='0 0 10 10'>";
        using var circular = new TempFile(".svg",
            start + "<g id='a'><use href='#a'/><rect width='5' height='5'/></g></svg>");
        Assert.NotEmpty(DrawingImporter.Import(circular.Path).Pieces);

        var deep = start + string.Concat(Enumerable.Repeat("<g>", 5000))
            + string.Concat(Enumerable.Repeat("</g>", 5000)) + "</svg>";
        using var nested = new TempFile(".svg", deep);
        Assert.Contains("lồng", DrawingImporter.Import(nested.Path).Notices[0].Text);
    }

    [Fact]
    public void Import_GivesUpOnAFileThatTakesTooLong()
    {
        using var file = new TempFile(".dxf", ManyLines());
        var limits = new ImportLimits { MaxTime = TimeSpan.FromMilliseconds(1) };
        var drawing = DrawingImporter.Import(file.Path, new ImportSettings { Limits = limits });
        Assert.Contains("quá lâu", Assert.Single(drawing.Notices).Text);
    }

    [Fact]
    public void Import_ReadsVietnameseTextInOldCoding()
    {
        // Windows-1258 writes Đ as D0, and Ề and Ắ as two letters: the vowel, then its tone.
        const string start = "0\nSECTION\n2\nHEADER\n9\n$ACADVER\n1\nAC1015\n9\n$DWGCODEPAGE\n3\nANSI_1258\n"
            + "0\nENDSEC\n0\nSECTION\n2\nENTITIES\n0\nTEXT\n8\n0\n10\n0\n20\n0\n40\n5\n1\n\u00D0\u00CA\u00CCN\n";
        const string circle = "0\nCIRCLE\n8\nKH\u00C3\u00ECC\n10\n0\n20\n0\n40\n5\n"
            + "0\nCIRCLE\n8\n0\n10\n0\n20\n0\n40\n9\n";
        const string end = "0\nENDSEC\n0\nEOF\n";
        using var words = new TempFile(".dxf", Encoding.Latin1.GetBytes(start + end));
        Assert.Contains("chỉ có chữ", Assert.Single(DrawingImporter.Import(words.Path).Notices).Text);

        using var both = new TempFile(".dxf", Encoding.Latin1.GetBytes(start + circle + end));
        var drawing = DrawingImporter.Import(both.Path);
        Assert.Contains(drawing.Notices, notice => notice.Text.Contains("\"ĐỀN\""));
        Assert.Contains(drawing.Shapes, group => group is { Layer: "KHẮC", Use: PathUse.Engrave });
    }

    [Theory]
    [InlineData("")]
    [InlineData("0\nSECTION\n2\nTABLES\n0\nENDSEC\n")]
    [InlineData("0\nSECTION\n2\nTABLES\n0\nTABLE\n2\nLAYER\n70\n1\n0\nLAYER\n2\nCAT\n70\n0\n62\n1\n6\nCONTINUOUS\n"
        + "0\nENDTAB\n0\nENDSEC\n")]
    public void Import_KeepsLayersTheFileForgotToList(string tables)
    {
        static string Circle(string layer, int radius) => $"0\nCIRCLE\n8\n{layer}\n10\n0\n20\n0\n40\n{radius}\n";
        using var file = new TempFile(".dxf", tables + "0\nSECTION\n2\nENTITIES\n" + Circle("CAT", 20)
            + Circle("KHAC", 10) + Circle("Vẽ thử", 5) + "0\nENDSEC\n0\nEOF\n");
        var drawing = DrawingImporter.Import(file.Path);
        Assert.Equal(["CAT", "KHAC", "Vẽ thử"], drawing.Shapes.Select(group => group.Layer));
        Assert.Equal([PathUse.Cut, PathUse.Engrave, PathUse.Cut], drawing.Shapes.Select(group => group.Use));
    }

    [Fact]
    public void Import_Pdf_ReadsWhatAnotherProgramDrew()
    {
        using var file = new TempFile(".pdf", []);
        using (var document = new PdfDocument())
        {
            var page = document.AddPage();
            using (var graphics = XGraphics.FromPdfPage(page, XGraphicsUnit.Millimeter))
            {
                graphics.DrawRectangle(new XPen(XColors.Red, 0.1), 20, 30, 100, 60);
                graphics.DrawEllipse(new XPen(XColors.Red, 0.1), 40, 40, 50, 30);
                graphics.DrawPolygon(XBrushes.Blue, [new(20, 120), new(60, 120), new(20, 150)], XFillMode.Winding);
            }
            document.Save(file.Path);
        }

        var drawing = DrawingImporter.Import(file.Path);
        var report = Sample.Describe(drawing);
        Assert.True(drawing.Pieces.Count == 2, report);
        AssertClose(6000 - Math.PI * 25 * 15 + 600, AreaOf(drawing), 0.001, report);
        Assert.Equal(["#FF0000", "#0000FF"], drawing.Shapes.Select(group => group.Color));
    }

    [Fact]
    public void Import_MeasuresPartsAsOpenNestsOwnReaderDoes()
    {
        var files = Directory.GetFiles(Path.Combine(Sample.Repository, "test-data", "readme-parts"), "*.dxf");
        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            var drawing = DrawingImporter.Import(file);
            var report = file + "\n" + Sample.Describe(drawing);
            AssertClose(Dxf.GetGeometry(file).Sum(entity => entity.Length), drawing.CutLengthAfterMm, 0.001, report);
            Assert.True(drawing is { Pieces.Count: 1, OpenPaths.Count: 0, Units.SuggestedFactor: 25.4 }, report);
        }
    }

    [Fact]
    public void Import_HonorsCancel()
    {
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(
            () => DrawingImporter.Import(Sample.PathOf("blocks.dxf"), null, cancel.Token));
    }

    [Fact]
    public void ImportMany_KeepsOrderAndGoesOnAfterABadFile()
    {
        string[] names = ["blocks.dxf", "missing.dxf", "packed.pdf", "shapes.svg", "curves.dxf", "old.dxf"];
        var paths = Enumerable.Range(0, 5).SelectMany(_ => names).Select(Sample.PathOf).ToList();
        var drawings = DrawingImporter.ImportMany(paths);
        for (var i = 0; i < paths.Count; i++)
        {
            var name = names[i % names.Length];
            Assert.Equal(name, drawings[i].FileName);
            Assert.Equal(name == "missing.dxf", drawings[i].Failed);
            if (!drawings[i].Failed)
                Assert.Equal(Sample.Truth(name, "pieces"), drawings[i].Pieces.Count);
        }
    }

    [Fact]
    public void Import_Reads20000LooseLinesInUnder3Seconds()
    {
        using var file = new TempFile(".dxf", ManyLines());
        DrawingImporter.Import(Sample.PathOf("old.dxf"));

        var watch = Stopwatch.StartNew();
        var drawing = DrawingImporter.Import(file.Path);
        watch.Stop();
        Assert.Equal(5000, drawing.Pieces.Count);
        Assert.Equal(500 * 40, drawing.DuplicateLengthMm, 3);
        Assert.Equal(5000 * 40, drawing.CutLengthAfterMm, 3);
        Assert.True(watch.Elapsed.TotalSeconds < 3, $"{watch.Elapsed.TotalSeconds:0.00} s");
    }

    // 5,000 squares in loose lines, every tenth one drawn twice.
    private static string ManyLines()
    {
        var text = new StringBuilder("0\nSECTION\n2\nENTITIES\n");
        for (var i = 0; i < 5000; i++)
        {
            var (x, y) = (i % 100 * 12, i / 100 * 12);
            for (var copy = 0; copy <= (i % 10 == 0 ? 1 : 0); copy++)
            {
                Line(x, y, x + 10, y);
                Line(x + 10, y, x + 10, y + 10);
                Line(x + 10, y + 10, x, y + 10);
                Line(x, y + 10, x, y);
            }
        }
        text.Append("0\nENDSEC\n0\nEOF\n");
        return text.ToString();

        void Line(int x1, int y1, int x2, int y2) =>
            text.Append($"0\nLINE\n8\n0\n10\n{x1}\n20\n{y1}\n11\n{x2}\n21\n{y2}\n");
    }

    private static double AreaOf(ImportedDrawing drawing) => drawing.Pieces.Sum(piece => piece.Shape.Area);

    private static void AssertClose(double expected, double actual, double share, string report) =>
        Assert.True(Math.Abs(actual - expected) <= share * expected, $"expected {expected}, got {actual}\n{report}");
}
