using Clipper2Lib;
using VietnamNest.Shop.Documents;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Tests.Documents;

public class CodePlacesTests
{
    // A code printed inside the mark next to it sent the fitter to glue the wrong piece there.
    [Theory]
    [InlineData("Ố Ế Ẩ ẫ ổ", 120)]
    [InlineData("Ố Ế Ẩ ẫ ổ", 150)]
    [InlineData("Ngọc Diệp", 80)]
    [InlineData("iIlLiI", 210)]
    public void Find_KeepsCodesOffOtherPiecesAndOnThePaper(string text, double height)
    {
        var pieces = SignPieces.Of(DocumentSamples.Sign(text, height, "inox-hat-chan")).Placed;
        var paper = pieces.Select(piece => Bounds.Of(piece.Shape)).Aggregate((all, one) => all.Include(one)).Grow(5);
        var places = CodePlaces.Find(pieces, pieces.Select(_ => (IReadOnlyList<PointD>)[]).ToList(), paper);
        var boxes = places.Select(place => BoxOf(place!)).ToList();
        for (var i = 0; i < pieces.Count; i++)
        {
            Assert.InRange(boxes[i].MinX, paper.MinX, paper.MaxX);
            Assert.InRange(boxes[i].MaxX, paper.MinX, paper.MaxX);
            var box = Region.Rectangle(boxes[i].MinX, boxes[i].MinY, boxes[i].Width, boxes[i].Height);
            for (var j = 0; j < pieces.Count; j++)
            {
                if (i != j)
                    Assert.True(pieces[j].Shape.Intersect(box).IsEmpty, $"{places[i]!.Text} on {pieces[j].Code}");
            }
        }
    }

    // Beside the foot of an L is far from its stem: the line is for the piece, not for the box around it.
    [Fact]
    public void Find_DrawsALineToAPieceThatOnlyItsBoxBringsNear()
    {
        var thin = Region.Rectangle(0, 0, 3, 300).Union(Region.Rectangle(0, 0, 100, 3));
        var block = Region.Rectangle(-200, -200, 190, 700);
        SignPiece[] pieces = [new("1", "", 0, true, true, thin), new("2", "", 1, true, true, block)];
        var paper = new Bounds(-200, -2, 200, 302);
        var place = CodePlaces.Find(pieces, [[], []], paper)[0]!;
        var distance = thin.Paths.SelectMany(path => path)
            .Min(point => Math.Abs(point.x - place.Middle.x) + Math.Abs(point.y - place.Middle.y));
        Assert.True(place.PointsTo is not null || distance < 20, $"{place.Middle}");
    }

    // With the dot of the next i nearer than its own, a code without a line names the wrong one.
    [Theory]
    [InlineData("iIlLiI", 80)]
    [InlineData("iIlLiI", 90)]
    [InlineData("Ngọc Diệp", 70)]
    public void Find_LeavesNoCodeNearerToAnotherPiece(string text, double height)
    {
        var pieces = SignPieces.Of(DocumentSamples.Sign(text, height, "inox-hat-chan")).Placed;
        var paper = pieces.Select(piece => Bounds.Of(piece.Shape)).Aggregate((all, one) => all.Include(one)).Grow(25);
        var places = CodePlaces.Find(pieces, pieces.Select(_ => (IReadOnlyList<PointD>)[]).ToList(), paper);
        for (var i = 0; i < pieces.Count; i++)
        {
            var (place, box) = (places[i]!, AreaOf(BoxOf(places[i]!)));
            if (place.PointsTo is not null || !pieces[i].Shape.Intersect(box).IsEmpty)
                continue;
            var own = Apart(box, pieces[i].Shape);
            Assert.All(pieces.Where(other => other != pieces[i]),
                other => Assert.True(Apart(box, other.Shape) > own, $"{place.Text} is nearer to {other.Code}"));
        }
    }

    // Straight up or down the line to the dot would run over a bar; from the right it does not.
    [Fact]
    public void Find_DrawsNoLineOverAnotherPiece()
    {
        var dot = Region.Rectangle(0, 0, 4, 4);
        var bars = Region.Rectangle(-60, -5, 90, 3).Union(Region.Rectangle(-60, 6, 90, 3))
            .Union(Region.Rectangle(-60, -5, 3, 14));
        SignPiece[] pieces = [new("1", "", 0, true, true, dot), new("2", "", 1, true, true, bars)];
        var place = CodePlaces.Find(pieces, [[], []], new Bounds(-100, -60, 160, 80))[0]!;
        var target = Assert.NotNull(place.PointsTo);
        var start = place.LineStart(target);
        for (var share = 0.0; share < 1; share += 0.01)
        {
            Assert.False(bars.Contains(start.x + (target.x - start.x) * share,
                start.y + (target.y - start.y) * share), $"{place.Middle} to {target}");
        }
    }

    private static Region AreaOf(Bounds box) => Region.Rectangle(box.MinX, box.MinY, box.Width, box.Height);

    // Found by growing the box until it meets the piece.
    private static double Apart(Region box, Region piece) =>
        0.1 * Enumerable.Range(1, 400).TakeWhile(i => box.Offset(0.1 * i).Intersect(piece).IsEmpty).Count();

    private static Bounds BoxOf(CodePlace place)
    {
        var (width, height) = (PrintText.Width(place.Text, place.Style), place.Style.CapitalMm);
        return new Bounds(place.Middle.x - width / 2, place.Middle.y - height / 2, place.Middle.x + width / 2,
            place.Middle.y + height / 2);
    }
}
