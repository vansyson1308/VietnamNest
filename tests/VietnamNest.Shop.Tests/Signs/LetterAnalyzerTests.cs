using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Tests.Signs;

public class LetterAnalyzerTests
{
    [Fact]
    public void Analyze_MeasuresStrokes()
    {
        foreach (var (name, draw) in SignSamples.Letters.Where(letter => letter.Name is not ("*" or "A")))
        {
            var letter = Analyze("mica-formex", 300, (name, draw(300)));
            Assert.InRange(letter.NarrowestStrokeMm, 59, 61);
            Assert.InRange(letter.Pieces[0].TypicalStrokeMm, 59, 62);
        }
    }

    [Fact]
    public void Analyze_FindsTheThinPartOfAnUnevenLetter()
    {
        var uneven = Region.Rectangle(0, 0, 60, 300).Union(Region.Rectangle(0, 0, 200, 12));
        Assert.InRange(Analyze("mica-formex", 300, ("L", uneven)).NarrowestStrokeMm, 11.8, 12.2);
    }

    [Fact]
    public void Analyze_DoesNotTakeAPointedEndForANarrowStroke()
    {
        // A slanted accent: 30 mm across, its ends cut level into sharp points.
        var accent = Region.From([[new(0, 0), new(37, 0), new(117, 64), new(80, 64)]]);
        Assert.InRange(Analyze("mica-formex", 300, ("´", accent)).NarrowestStrokeMm, 20, 26);
    }

    [Fact]
    public void Analyze_TreatsAMarkAndItsMirrorImageAlike()
    {
        var accent = Region.From([[new(0, 0), new(37, 0), new(117, 64), new(80, 64)]]);
        var acute = Analyze("mica-sang-nhom", 300, ("´", accent)).SmallestHeightMm!.Value;
        var grave = Analyze("mica-sang-nhom", 300, ("`", accent.Mirror().Move(117, 0))).SmallestHeightMm!.Value;
        Assert.InRange(grave, acute - 10, acute + 10);
        Assert.InRange(acute, 200, 600);
    }

    [Fact]
    public void Analyze_CountsLoosePieces()
    {
        var dotted = SignSamples.I(300).Union(Region.Circle(30, 360, 30));
        var letter = Analyze("mica-formex", 300, ("i", dotted));
        Assert.Equal(2, letter.PieceCount);
        Assert.Equal(new[] { "thân chữ", "mảnh 2" }, letter.Pieces.Select(piece => piece.Name).Order().Reverse());
        Assert.InRange(letter.Pieces.Single(piece => piece.Name == "mảnh 2").TypicalStrokeMm, 59, 61);
    }

    [Theory]
    [InlineData("mica-formex", 30)]
    [InlineData("ton-khong-den", 80)]
    [InlineData("inox-mat-mica", 130)]
    public void Analyze_GivesTheSmallestHeight(string constructionId, double atLeast)
    {
        // Strokes are a fifth of the height: 5, 15 and 25 mm need 25, 75 and 125 mm.
        var letter = Analyze(constructionId, 300, ("I", SignSamples.I(300)));
        Assert.InRange(letter.SmallestHeightMm!.Value, atLeast, atLeast + 40);
    }

    private static LetterAnalysis Analyze(string constructionId, double height, (string, Region) letter) =>
        Assert.Single(LetterAnalyzer.Analyze(SignSamples.Spec(constructionId), SignSamples.Row(height, letter),
            SignSamples.Prices));
}
