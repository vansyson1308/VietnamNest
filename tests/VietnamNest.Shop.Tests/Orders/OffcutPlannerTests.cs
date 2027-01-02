using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Tests.Orders;

public class OffcutPlannerTests
{
    private const string Material = "mica-sua-3";
    private static readonly PriceBook Prices = SamplePrices.Create();
    private static readonly OffcutSettings RectanglesOnly = new() { AllowLShapes = false };

    /// <summary>A 600 x 400 part at (10, 10) keeps 615 x 415 of the corner once 5 mm is left around it.</summary>
    [Fact]
    public void Propose_KeepsAnLAroundOnePart()
    {
        var sheet = Sheet(Region.Rectangle(10, 10, 600, 400));
        var piece = OffcutPlanner.Propose(sheet, Prices).Single();
        var expected = Region.Rectangle(0, 0, 2440, 1220).Subtract(Region.Rectangle(0, 0, 615, 415));
        Assert.Equal(2_721_575, piece.OnSheet.Area, 1);
        Assert.Equal(0, expected.Subtract(piece.OnSheet).Area, 1);
        Assert.False(piece.IsRectangle);
        Assert.Equal(6, piece.OnSheet.Paths.Single().Count);
        // Its share of an 892,000 sheet.
        Assert.InRange(piece.ValueVnd, 815_521, 815_524);
        Assert.Equal(new[] { 415.0, 615.0 }, piece.Cuts.Select(Length).Order().ToArray());
    }

    [Fact]
    public void Propose_CutsTheSameSheetIntoRectanglesWhenAsked()
    {
        var pieces = OffcutPlanner.Propose(Sheet(Region.Rectangle(10, 10, 600, 400)), Prices, RectanglesOnly);
        Assert.Equal(2, pieces.Count);
        AssertSize(pieces[0], 1825, 1220);
        AssertSize(pieces[1], 615, 805);
        // The second piece shares an edge with the first, which is cut once.
        Assert.Equal(1220, pieces[0].Cuts.Sum(Length), 3);
        Assert.Equal(615, pieces[1].Cuts.Sum(Length), 3);
    }

    [Fact]
    public void Propose_KeepsTheEndOfASheetAsARectangle()
    {
        var pieces = OffcutPlanner.Propose(Sheet(Region.Rectangle(10, 10, 1500, 1200)), Prices);
        AssertSize(pieces.Single(), 925, 1220);
        Assert.Equal(0, pieces[0].Shape.MinX);
    }

    [Fact]
    public void Propose_LeavesSmallPiecesOut()
    {
        // 140 mm at the end and 20 mm above.
        Assert.Empty(OffcutPlanner.Propose(Sheet(Region.Rectangle(0, 0, 2295, 1195)), Prices));
        // 200 x 200 mm is long enough on both sides but under 0.05 m².
        var sheet = Sheet(Region.Rectangle(0, 0, 2440, 1220).Subtract(Region.Rectangle(995, 495, 210, 210)));
        Assert.Empty(OffcutPlanner.Propose(sheet, Prices));
        Assert.Single(OffcutPlanner.Propose(sheet, Prices, new OffcutSettings { MinimumAreaM2 = 0.03 }));
    }

    [Fact]
    public void Propose_KeepsTheInsideOfALargeLetter()
    {
        var ring = Region.Rectangle(0, 0, 2440, 1220).Subtract(Region.Rectangle(600, 300, 1000, 500));
        AssertSize(OffcutPlanner.Propose(Sheet(ring), Prices).Single(), 990, 490);
    }

    [Fact]
    public void Propose_GivesNothingForAnUncutSheet() => Assert.Empty(OffcutPlanner.Propose(Sheet(), Prices));

    [Fact]
    public void Propose_StaysInsideAnOffcutThatIsNotARectangle()
    {
        var outline = Region.Rectangle(0, 0, 1000, 1000).Subtract(Region.Rectangle(600, 600, 400, 400));
        var stock = Stock(1000, 1000) with { Outline = outline };
        var sheet = new CutSheet(1, stock, [Place(Region.Rectangle(0, 0, 200, 200))]);
        var pieces = OffcutPlanner.Propose(sheet, Prices);
        Assert.NotEmpty(pieces);
        foreach (var piece in pieces)
        {
            Assert.Equal(0, piece.OnSheet.Subtract(outline).Area, 2);
            Assert.All(piece.Cuts, cut => Assert.True(
                outline.Contains((cut.From.x + cut.To.x) / 2, (cut.From.y + cut.To.y) / 2)));
        }
    }

    [Theory]
    [InlineData(1, 2440, 1220)]
    [InlineData(2, 2438, 1219)]
    [InlineData(3, 3000, 1500)]
    [InlineData(4, 1830.5, 1220.3)]
    [InlineData(5, 2440, 1220)]
    [InlineData(6, 2440, 1220)]
    public void Propose_NeverTouchesAPartOrAnotherPiece(int seed, double length, double width)
    {
        var random = new Random(seed);
        var parts = Enumerable.Range(0, 3 + seed * 2).Select(_ => RandomPart(random, length * 0.7, width)).ToList();
        var sheet = new CutSheet(1, Stock(length, width), parts);
        var taken = Region.UnionAll(parts.Select(part => part.OnSheet())).Offset(4.9);
        var whole = Region.Rectangle(0, 0, length, width);
        var pieces = OffcutPlanner.Propose(sheet, Prices);
        Assert.NotEmpty(pieces);
        foreach (var piece in pieces)
        {
            Assert.Equal(0, piece.OnSheet.Intersect(taken).Area, 2);
            Assert.Equal(0, piece.OnSheet.Subtract(whole).Area, 2);
            Assert.True(piece.AreaM2 >= 0.05);
            // Anything narrower than 150 mm would vanish when shrunk 74.9 mm from both sides.
            var regrown = piece.OnSheet.Offset(-74.9, CornerStyle.Sharp).Offset(74.9, CornerStyle.Sharp);
            Assert.InRange(piece.OnSheet.Area - regrown.Area, -5, 5);
            Assert.Single(piece.OnSheet.Pieces());
            Assert.All(pieces.Where(other => other != piece),
                other => Assert.Equal(0, piece.OnSheet.Intersect(other.OnSheet).Area, 2));
        }
    }

    /// <summary>Checks the first rectangle against every rectangle there is on a small sheet.</summary>
    [Fact]
    public void Propose_FindsTheLargestRectangle()
    {
        var settings = new OffcutSettings
        {
            AllowLShapes = false,
            ClearanceMm = 0,
            MinimumSideMm = 10,
            MinimumAreaM2 = 0,
            MaximumPieces = 1,
        };
        for (var seed = 0; seed < 40; seed++)
        {
            var random = new Random(seed);
            var boxes = Enumerable.Range(0, 5).Select(_ => (X: random.Next(18), Y: random.Next(10),
                Width: random.Next(1, 6), Height: random.Next(1, 5))).ToList();
            var parts = boxes.Select(box =>
                Place(Region.Rectangle(box.X * 5, box.Y * 5, box.Width * 5, box.Height * 5)));
            var found = OffcutPlanner.Propose(new CutSheet(1, Stock(100, 60), parts.ToList()), Prices, settings);
            Assert.Equal(LargestByTryingAll(boxes) * 25, found.Sum(piece => piece.OnSheet.Area), 2);
        }
    }

    private static int LargestByTryingAll(List<(int X, int Y, int Width, int Height)> boxes)
    {
        var all = from x in Enumerable.Range(0, 19)
                  from y in Enumerable.Range(0, 11)
                  from width in Enumerable.Range(2, 19 - x)
                  from height in Enumerable.Range(2, 11 - y)
                  where boxes.All(box => box.X >= x + width || box.X + box.Width <= x
                      || box.Y >= y + height || box.Y + box.Height <= y)
                  select width * height;
        return all.DefaultIfEmpty(0).Max();
    }

    private static PlacedPart RandomPart(Random random, double length, double width)
    {
        var (x, y) = (random.NextDouble() * (length - 320), random.NextDouble() * (width - 320));
        var size = 60 + random.NextDouble() * 200;
        var shape = random.Next(2) == 0
            ? Region.Rectangle(0, 0, size, size / 2)
            : Region.Circle(size / 2, size / 2, size / 2);
        return new PlacedPart(Part(shape), x + 40, y + 40, 0);
    }

    private static CutSheet Sheet(params Region[] parts) =>
        new(1, Stock(2440, 1220), parts.Select(Place).ToList());

    private static PlacedPart Place(Region shape) => new(Part(shape), 0, 0, 0);

    private static CutPart Part(Region shape) =>
        new() { Id = "a", Name = "a", Shape = shape, MaterialId = Material };

    private static SheetStock Stock(double length, double width) => new()
    {
        Id = "tam",
        Name = "Tấm",
        MaterialId = Material,
        LengthMm = length,
        WidthMm = width,
    };

    private static double Length(FreeingCut cut) =>
        Math.Sqrt(Math.Pow(cut.To.x - cut.From.x, 2) + Math.Pow(cut.To.y - cut.From.y, 2));

    private static void AssertSize(OffcutProposal piece, double length, double width)
    {
        Assert.True(piece.IsRectangle);
        Assert.Equal(length, piece.Shape.Width, 3);
        Assert.Equal(width, piece.Shape.Height, 3);
    }
}
