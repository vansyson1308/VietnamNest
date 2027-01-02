using System.Text.RegularExpressions;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Tests.Fonts;
using VietnamNest.Shop.Tests.Workflows;

namespace VietnamNest.Shop.Tests.Signs;

/// <summary>Panels with two lines of letters, whose accents reach toward or into the line above.</summary>
public sealed class CutOutPanelLinesTests : IDisposable
{
    private readonly ShopFloor floor = new();

    public void Dispose() => floor.Dispose();

    // This one could not be worked out at all: a scrap of acrylic had no letter to be named after.
    [Theory]
    [InlineData("KHU", "ĐỖ XE")]
    [InlineData("U", "Ỗ")]
    [InlineData("CÀ PHÊ", "SỮA ĐÁ")]
    public void Draft_WorksAtEveryGap(string above, string below)
    {
        for (var gap = 20; gap <= 200; gap += 10)
        {
            var build = Draft(above, below, gap);
            var acrylic = AcrylicOf(build);
            Assert.NotEmpty(acrylic);
            Assert.All(acrylic, part => Assert.Contains("chữ", part.Name));
            Assert.All(build.Parts, part => Assert.False(part.Shape.Offset(-0.9).IsEmpty, $"{part.Name} at {gap}"));
        }
    }

    [Fact]
    public void Draft_JoinsTheAcrylicBetweenTheLines()
    {
        var checkedGaps = 0;
        for (var gap = 100; gap <= 200; gap += 2)
        {
            var build = Draft("H", "Ể", gap);
            var lines = build.Artwork.Glyphs.GroupBy(glyph => glyph.Line)
                .Select(line => Region.UnionAll(line.Select(glyph => glyph.Shape))).ToList();
            if (!lines[0].Offset(1.2).Intersect(lines[1]).IsEmpty)
                continue;
            checkedGaps++;
            var acrylic = AcrylicOf(build);
            var holes = lines.Sum(line => line.Area);
            // Every hole is backed without a seam when each sheet, moved over its line, hides all of it.
            var backed = acrylic.Sum(part => lines.Max(line => BackedBy(part.Shape, line)));
            Assert.Equal(holes, backed, 1.0);
        }
        Assert.True(checkedGaps >= 3, $"{checkedGaps}");
    }

    // Shrunk with sharp corners, the acrylic had spikes cut into it from inside corners as of S, K and R.
    [Fact]
    public void Draft_BacksEveryOpeningWithALipAllRound()
    {
        foreach (var font in TestFonts.Vietnamese())
        {
            foreach (var letter in "SKRAXYMWGẢ28&")
            {
                var spec = ShopFloor.Sign("alu-khoet", ($"{letter}", 300));
                spec = spec with { Lines = [spec.Lines[0] with { Font = TestFonts.Choice(font) }] };
                var build = floor.Session.DraftSign(spec, new Customer()).Build;
                var opening = Region.UnionAll(build.Artwork.Glyphs.Select(glyph => glyph.Shape));
                var acrylic = Assert.Single(AcrylicOf(build)).Shape;
                var bare = BareArea(acrylic, opening.Offset(11.5));
                Assert.True(bare < 1, $"{letter} {Path.GetFileName(font)}: {bare:0} mm² without acrylic");
            }
        }
    }

    // The acrylic is drawn from its own corner and its sharp corners reach out further than the lip, so it is
    // slid about for the place where it covers most.
    private static double BareArea(Region acrylic, Region wanted)
    {
        var (x, y) = (wanted.MinX - acrylic.MinX, wanted.MinY - acrylic.MinY);
        var least = BareAt(x, y);
        for (var step = 8.0; step > 0.05; step /= 2)
        {
            var hasMoved = true;
            while (hasMoved)
            {
                hasMoved = false;
                foreach (var (across, up) in new (double, double)[] { (step, 0), (-step, 0), (0, step), (0, -step) })
                {
                    var bare = BareAt(x + across, y + up);
                    if (bare >= least)
                        continue;
                    (x, y, least, hasMoved) = (x + across, y + up, bare, true);
                }
            }
        }
        return least;

        double BareAt(double across, double up) => wanted.Subtract(acrylic.Move(across, up)).Area;
    }

    // The two sheets meet halfway between the letters: 7 mm apart, each has 3 mm left to be glued by.
    [Fact]
    public void CloseLines_AreToldTheirNarrowRim_AndTheAdvisedGapWidensIt()
    {
        var clear = NarrowestBetweenLines(Draft("HH", "HH", 100)) - 100;
        var notice = Assert.Single(Draft("HH", "HH", 7 - clear).Notices, IsAboutRim);
        Assert.Contains("chỉ còn 3 mm", notice.Text);
        var advised = double.Parse(Regex.Match(notice.Text, @"dòng dưới từ (-?\d+) mm").Groups[1].Value);
        var asTold = Draft("HH", "HH", advised);
        Assert.DoesNotContain(asTold.Notices, IsAboutRim);
        Assert.InRange(NarrowestBetweenLines(asTold), 11, 12.5);
        Assert.DoesNotContain(Draft("HH", "HH", 60).Notices, IsAboutRim);
    }

    private static bool IsAboutRim(Notice notice) => notice.Text.Contains("mép mica độn");

    private static double NarrowestBetweenLines(SignBuild build) =>
        build.Artwork.Glyphs.Where(glyph => glyph.Line == 0).Min(glyph => glyph.Shape.MinY)
        - build.Artwork.Glyphs.Where(glyph => glyph.Line == 1).Max(glyph => glyph.Shape.MaxY);

    // A stem on the left, flat feet and a flat head: the acrylic ends 12 mm beside them, and above or below the line.
    private static double BackedBy(Region sheet, Region line) =>
        new[] { line.MinY - 12 - sheet.MinY, line.MaxY + 12 - sheet.MaxY }
            .Max(up => sheet.Move(line.MinX - 12 - sheet.MinX, up).Intersect(line).Area);

    private static List<CutPart> AcrylicOf(SignBuild build) =>
        build.Parts.Where(part => part.Name.StartsWith("Mica độn", StringComparison.Ordinal)).ToList();

    private SignBuild Draft(string above, string below, double gap)
    {
        var spec = ShopFloor.Sign("alu-khoet", (above, 300), (below, 300));
        spec = spec with { Lines = spec.Lines.Select(line => line with { GapBelowMm = gap }).ToList() };
        return floor.Session.DraftSign(spec, new Customer()).Build;
    }
}
