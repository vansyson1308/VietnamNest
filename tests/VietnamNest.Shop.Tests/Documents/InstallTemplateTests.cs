using VietnamNest.Shop.Documents;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Tests.Signs;
using static VietnamNest.Shop.Tests.Documents.DocumentSamples;

namespace VietnamNest.Shop.Tests.Documents;

public class InstallTemplateTests
{
    private const double Exact = 0.1;

    /// <summary>Four squares with known corners, 3 m from the first to the last edge.</summary>
    private static SignBuild Blocks(double length = 3000, double side = 300)
    {
        var artwork = new SignArtwork(new[] { 0, 700, 1900, length - side }.Select((x, i) => new SignGlyph
        {
            Text = $"Hình {i + 1}",
            Shape = Region.Rectangle(x, 0, side, side),
            HeightMm = side,
        }).ToList());
        return new SignBuild
        {
            Spec = new SignSpec { Name = "MẪU", Construction = SignConstructions.Defaults().Last() },
            Artwork = artwork,
            ReturnDepthMm = 0,
        };
    }

    private static List<ProbedPath> Squares(PdfProbe page, double side = 300) => page.Paths
        .Where(path => path.Stroked && path.Points.Count is 4 or 5
            && Math.Abs(Width(path) - side) < 1 && Math.Abs(Height(path) - side) < 1)
        .OrderBy(path => path.Points.Min(point => point.X)).ToList();

    private static double Width(ProbedPath path) => path.Points.Max(p => p.X) - path.Points.Min(p => p.X);

    private static double Height(ProbedPath path) => path.Points.Max(p => p.Y) - path.Points.Min(p => p.Y);

    [Fact]
    public void WriteInstallTemplate_OnARoll_KeepsEveryCornerWithinATenthOverThreeMeters()
    {
        var page = Template(Blocks(), new TemplateSettings { RollWidthMm = 900 }).Single();
        Assert.Equal(900, page.HeightMm, 0.01);
        var squares = Squares(page);
        Assert.Equal(4, squares.Count);
        var left = squares[0].Points.Min(point => point.X);
        var bottom = squares[0].Points.Max(point => point.Y);
        foreach (var (square, x) in squares.Zip(new[] { 0.0, 700, 1900, 2700 }))
        {
            Assert.InRange(square.Points.Min(point => point.X) - left, x - Exact, x + Exact);
            Assert.InRange(square.Points.Max(point => point.X) - left, x + 300 - Exact, x + 300 + Exact);
            Assert.InRange(bottom - square.Points.Min(point => point.Y), 300 - Exact, 300 + Exact);
            Assert.InRange(square.Points.Max(point => point.Y), bottom - Exact, bottom + Exact);
        }
    }

    [Fact]
    public void WriteInstallTemplate_RealLetters_MatchTheSignPointByPoint()
    {
        var sign = Sign("PHỞ 24", 450);
        var page = Template(sign, new TemplateSettings { RollWidthMm = 1200 }).Single();
        var outline = sign.Artwork.Glyphs.SelectMany(glyph => glyph.Shape.Paths).ToList();
        var drawn = page.Paths.Where(path => path.Stroked && path.Points.Count > 3)
            .OrderByDescending(path => Width(path) * Height(path)).ToList();
        var first = outline.MaxBy(path => path.Max(p => p.x) - path.Min(p => p.x))!;
        var same = drawn.First(path => Math.Abs(Width(path) - (first.Max(p => p.x) - first.Min(p => p.x))) < Exact);
        var dx = same.Points.Min(p => p.X) - first.Min(p => p.x);
        var dy = same.Points.Max(p => p.Y) + first.Min(p => p.y);
        foreach (var path in outline)
        {
            Assert.Contains(drawn, line =>
                Math.Abs(line.Points.Min(p => p.X) - dx - path.Min(p => p.x)) < Exact
                && Math.Abs(line.Points.Max(p => p.X) - dx - path.Max(p => p.x)) < Exact
                && Math.Abs(dy - line.Points.Max(p => p.Y) - path.Min(p => p.y)) < Exact
                && Math.Abs(dy - line.Points.Min(p => p.Y) - path.Max(p => p.y)) < Exact);
        }
    }

    [Theory]
    [InlineData(TemplatePaper.A4, 210, 297)]
    [InlineData(TemplatePaper.A3, 297, 420)]
    public void WriteInstallTemplate_OnOfficePaper_JoinsAtTheCrosses(TemplatePaper paper, double shortSide,
        double longSide)
    {
        var sign = Blocks(2200, 150);
        var settings = new TemplateSettings { Paper = paper };
        var size = ShopDocuments.MeasureInstallTemplate(sign, settings);
        var pages = Template(sign, settings);
        Assert.Equal(size.SheetCount + 1, pages.Count);
        Assert.Contains("100 mm", pages[0].AllText);
        var sheets = pages.Skip(1).ToList();
        Assert.All(sheets, sheet =>
        {
            Assert.Equal(shortSide, Math.Min(sheet.WidthMm, sheet.HeightMm), 0.01);
            Assert.Equal(longSide, Math.Max(sheet.WidthMm, sheet.HeightMm), 0.01);
        });
        // Lay the second sheet over the first by their crosses: a block drawn on both must coincide.
        for (var i = 0; i + 1 < size.Columns; i++)
        {
            var (here, next) = (sheets[i], sheets[i + 1]);
            var shift = Crosses(here).Max(x => x) - Crosses(next).Min(x => x);
            var overlap = here.WidthMm - 2 * 7 - shift;
            Assert.InRange(overlap, 9.99, 10.01);
            var shared = Squares(here, 150).Select(square => square.Points.Min(p => p.X) - shift)
                .Where(x => Squares(next, 150).Any(square => Math.Abs(square.Points.Min(p => p.X) - x) < 20)).ToList();
            Assert.All(shared, x =>
                Assert.Contains(Squares(next, 150), square => Math.Abs(square.Points.Min(p => p.X) - x) < Exact));
        }
    }

    /// <summary>X of the registration crosses: upright lines exactly 8 mm long.</summary>
    private static List<double> Crosses(PdfProbe page) => page.Paths
        .Where(path => path.Points.Count == 2 && Width(path) < 0.001 && Math.Abs(Height(path) - 8) < 0.001)
        .Select(path => path.Points[0].X).ToList();

    [Theory]
    [InlineData(TemplatePaper.Roll, 2200, 1000)]
    [InlineData(TemplatePaper.Roll, 600, 100)]
    [InlineData(TemplatePaper.A4, 2200, 100)]
    public void WriteInstallTemplate_EverySheetHasAnExactScaleBar(TemplatePaper paper, double width, double bar)
    {
        var sign = Blocks() with { Artwork = OneBlock(width, 300) };
        var pages = Template(sign, new TemplateSettings { Paper = paper });
        var sheets = pages.Where(page => page.AllText.Contains($"Đo đúng {bar} mm mới dán")).ToList();
        Assert.Equal(ShopDocuments.MeasureInstallTemplate(sign, new TemplateSettings { Paper = paper }).SheetCount,
            sheets.Count);
        foreach (var page in sheets)
            Assert.Contains(page.Paths, path => path.Points.Count == 2 && Math.Abs(Width(path) - bar) < 0.01);
    }

    private static SignArtwork OneBlock(double width, double height) => new([new SignGlyph
    {
        Text = "Hình", Shape = Region.Rectangle(0, 0, width, height), HeightMm = height,
    }]);

    [Fact]
    public void WriteInstallTemplate_ALongSign_StaysBelowTheLongestPdfPage()
    {
        var sign = Blocks(12_000, 500);
        var size = ShopDocuments.MeasureInstallTemplate(sign, new TemplateSettings { RollWidthMm = 600 });
        var pages = Template(sign, new TemplateSettings { RollWidthMm = 600 });
        Assert.Equal(size.SheetCount, pages.Count);
        Assert.Equal((3, 1), (size.Columns, size.Rows));
        Assert.All(pages, page => Assert.InRange(page.WidthMm, 4000, 5000));
        Assert.Equal(4, pages.Sum(page => Squares(page, 500).Count(square =>
            square.Points.Min(p => p.X) >= 0 && square.Points.Max(p => p.X) <= page.WidthMm)));
    }

    [Theory]
    [InlineData(1000, 400, TemplatePaper.Roll, 600, 1)]
    [InlineData(400, 1500, TemplatePaper.Roll, 600, 1)]
    [InlineData(1000, 1000, TemplatePaper.Roll, 600, 2)]
    [InlineData(250, 150, TemplatePaper.A4, 0, 1)]
    public void MeasureInstallTemplate_TakesTheFewestSheets(double width, double height, TemplatePaper paper,
        double roll, int sheets)
    {
        var sign = Blocks() with { Artwork = OneBlock(width, height) };
        var settings = new TemplateSettings { Paper = paper, RollWidthMm = roll };
        var size = ShopDocuments.MeasureInstallTemplate(sign, settings);
        Assert.Equal(sheets, size.SheetCount);
    }

    [Theory]
    [InlineData("mica-sang-nhom", 300)]
    [InlineData("mica-sang-formex", 150)]
    [InlineData("inox-hat-chan", 600)]
    public void Of_KeepsHolesInsideTheLetterAndOffTheLeds(string construction, double height)
    {
        var sign = Sign("CÀ PHÊ ẤM", height, construction);
        var pieces = SignPieces.Of(sign).Placed;
        var bodies = pieces.Where(piece => piece.Name == PieceGroup.BodyName).ToList();
        Assert.Equal(7, bodies.Count);
        foreach (var piece in pieces)
        {
            var modules = sign.Leds!.Positions.Where(led => led.Glyph == piece.Glyph)
                .Select(led => Region.Rectangle(-37.5, -6, 75, 12).Rotate(led.Radians).Move(led.X, led.Y)).ToList();
            foreach (var hole in MountPoints.Of(piece, sign.Leds))
            {
                var screw = Region.Circle(hole.x, hole.y, MountPoints.HoleMm / 2);
                Assert.True(screw.Offset(4).Subtract(piece.Shape).Area < 0.1, $"hole near the side of {piece.Code}");
                Assert.All(modules, module => Assert.True(module.Intersect(screw).IsEmpty, "hole under a module"));
            }
        }
        Assert.All(bodies, body => Assert.NotEmpty(MountPoints.Of(body, sign.Leds)));
    }

    [Fact]
    public void WriteInstallTemplate_NamesEveryLooseMarkWithTheCodeCutIntoIt()
    {
        var sign = Sign("CÀ PHÊ ẤM");
        var text = Template(sign, new TemplateSettings()).Single().Texts.Select(item => item.Text).ToList();
        Assert.Contains(text, item => item.EndsWith("dấu huyền"));
        Assert.Contains(text, item => item.EndsWith("dấu sắc"));
        foreach (var piece in SignPieces.Of(sign).Placed)
        {
            Assert.Contains(text, item => item == piece.Code || item == $"{piece.Code} {piece.Name}");
            Assert.Contains(sign.Parts, part => part.Id.StartsWith(piece.Code + "-"));
        }
    }

    [Fact]
    public void Of_ReadsTheSignsLetterFromItsParts()
    {
        var sign = Sign("AN");
        var second = sign with { Parts = sign.Parts.Select(part => part with { Id = "B" + part.Id }).ToList() };
        Assert.Equal(["B1-1", "B2-1"], SignPieces.Of(second).Groups.Select(group => group.Code));
    }

    [Fact]
    public void WriteInstallTemplate_NothingToDraw_SaysSoInVietnamese()
    {
        var empty = Blocks() with { Artwork = new SignArtwork([]) };
        var error = Assert.Throws<ArgumentException>(() => Template(empty, new TemplateSettings()));
        Assert.StartsWith("Biển chưa có chữ", error.Message);
        Assert.Equal(0, ShopDocuments.MeasureInstallTemplate(empty, new TemplateSettings()).SheetCount);
    }
}
