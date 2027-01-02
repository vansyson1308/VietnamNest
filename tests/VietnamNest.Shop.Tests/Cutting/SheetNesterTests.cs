using System.Diagnostics;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Shapes;
using static VietnamNest.Shop.Tests.Cutting.CutShapes;

namespace VietnamNest.Shop.Tests.Cutting;

[Collection(TimedTests.Name)]
public class SheetNesterTests
{
    [Fact]
    public void Outline_HoldsThePieceWithFewPoints()
    {
        var shape = LetterO();
        var outline = NestOutline.For(shape, 100);
        Assert.True(shape.Subtract(outline).Area < 0.01);
        Assert.True(outline.Subtract(shape.Offset(NestOutline.MaxGrowth + 0.001)).Area < 0.01);
        Assert.True(outline.Paths.Sum(path => path.Count) < shape.Paths.Sum(path => path.Count) * 0.7);
        Assert.Equal(2, outline.Paths.Count);
    }

    [Fact]
    public void Outline_OfAFloralShapeStaysSmall()
    {
        // A gear of 60 round teeth: thousands of points that no search needs.
        var teeth = Enumerable.Range(0, 60).Select(i => i * Math.PI / 30)
            .Select(at => Region.Circle(200 * Math.Cos(at), 200 * Math.Sin(at), 9));
        var shape = Region.UnionAll([Region.Circle(0, 0, 200), .. teeth]);
        var outline = NestOutline.For(shape, 100);
        Assert.True(shape.Subtract(outline).Area < 0.01);
        Assert.True(outline.Subtract(shape.Offset(NestOutline.CoarseGrowth + 0.001)).Area < 0.01);
        Assert.InRange(outline.Paths.Sum(path => path.Count), 60, shape.Paths.Sum(path => path.Count) / 4);
    }

    [Fact]
    public void Gap_MeasuresBetweenPiecesAndInsideHoles()
    {
        var ring = LetterO(100, 30);
        Assert.Equal(15, LayoutCheck.Gap(ring, Region.Rectangle(115, -5, 20, 10), 50), 2);
        Assert.Equal(0, LayoutCheck.Gap(ring, Region.Rectangle(75, -5, 20, 10), 50));
        Assert.Equal(70 - 40, LayoutCheck.Gap(ring, Region.Circle(0, 0, 40), 50), 1);
        Assert.Equal(double.PositiveInfinity, LayoutCheck.Gap(ring, Region.Rectangle(300, 0, 5, 5), 50));
    }

    [Fact]
    public void Offenders_FindWhatOverlapsOrLeavesTheSheet()
    {
        var square = Part("s", Region.Rectangle(0, 0, 100, 100));
        var sheet = new CutSheet(1, Sheet(500, 300), [
            new PlacedPart(square, 10, 10, 0),
            new PlacedPart(square, 112, 10, 0),
            new PlacedPart(square, 230, 10, 0),
            new PlacedPart(square, 395, 10, 0),
        ]);
        Assert.Equal([1, 3], LayoutCheck.Offenders(sheet, 3, 10));
    }

    [Fact]
    public void Plan_GivesAPanelAsLargeAsTheSheetASheetOfItsOwn()
    {
        var panel = Part("panel", Region.Rectangle(0, 0, 500, 2440), 2);
        var plan = SheetNester.Plan([panel, Part("l", LetterL())], [Sheet()], Quick).Single();
        Assert.True(plan.IsComplete);
        Assert.Equal(2, plan.Sheets.Count(sheet => ReferenceEquals(sheet.Parts[0].Part, panel)));
        var placed = plan.Sheets[0].Parts.Single().OnSheet();
        Assert.Equal((0.0, 2440.0), (Math.Round(placed.MinX, 3), Math.Round(placed.MaxX, 3)));
        Assert.Equal(Quick.EffectiveMarginMm, placed.MinY, 3);
        Assert.Equal(Enumerable.Range(1, plan.Sheets.Count), plan.Sheets.Select(sheet => sheet.Number));
    }

    [Fact]
    public void Plan_PlacesEveryPieceOfASign()
    {
        CutPart[] parts =
        [
            Part("o", OvalO(), 3), Part("l", LetterL(), 3), Part("star", Star(), 2), Part("accent", Accent(), 6),
            Part("back-o", OvalO(), 3, "formex-5"), Part("back-l", LetterL(), 2, "formex-5"),
        ];
        var notes = new List<NestProgressNote>();
        var plans = SheetNester.Plan(parts, [Sheet(), Sheet(material: "formex-5")], Quick, new Notes(notes.Add));
        Assert.Equal([Mica, "formex-5"], plans.Select(plan => plan.MaterialId));
        Assert.All(plans, plan => Assert.True(plan.IsComplete));
        Assert.All(plans, plan => Assert.Single(plan.Sheets));
        foreach (var part in parts)
            Assert.Equal(part.Quantity, Placed(plans, part));
        Assert.Contains(notes, note => note is { MaterialId: Mica, SheetCount: 1 } && note.Text.Contains("1 tấm"));
        foreach (var sheet in plans.SelectMany(plan => plan.Sheets))
            AssertSound(sheet, Quick);
    }

    [Fact]
    public void Plan_UsesTheInsideOfLetters()
    {
        // The O fills the sheet, so the two L only fit inside it.
        var ring = Region.Circle(0, 0, 295).Subtract(Region.Circle(0, 0, 220));
        CutPart[] parts = [Part("o", ring), Part("l", LetterL(), 2), Part("accent", Accent(), 3)];
        var plan = SheetNester.Plan(parts, [Sheet(620, 620, quantity: 1)], Quick).Single();
        Assert.Empty(plan.Unplaced);
        AssertSound(Assert.Single(plan.Sheets), Quick);
        var inside = plan.Sheets[0].Parts.Count(part => part.Part.Id == "l" && IsNear(part.OnSheet(), 310, 228));
        Assert.Equal(2, inside);
    }

    [Fact]
    public void Plan_SaysWhatDoesNotFitAndWhy()
    {
        CutPart[] parts =
            [Part("big", Region.Rectangle(0, 0, 2600, 1300)), Part("l", LetterL()), Part("none", Region.Empty)];
        var plan = SheetNester.Plan(parts, [Sheet()], Quick).Single();
        Assert.Single(plan.Sheets);
        var big = plan.Unplaced.Single(left => left.Part.Id == "big");
        Assert.Contains("2600 × 1300 mm", big.Reason);
        Assert.Contains("2420 × 1200 mm", big.Reason);
        Assert.Contains("không có hình", plan.Unplaced.Single(left => left.Part.Id == "none").Reason);

        var noStock = SheetNester.Plan([Part("l", LetterL(), 2)], [Sheet(material: "khác")], Quick).Single();
        Assert.Equal(2, Assert.Single(noStock.Unplaced).Quantity);
        Assert.Contains("Chưa có tấm", noStock.Unplaced[0].Reason);
    }

    [Fact]
    public void Plan_ReportsWhenSheetsRunOut()
    {
        var square = Part("p", Region.Rectangle(0, 0, 400, 400), 3);
        var plan = SheetNester.Plan([square], [Sheet(500, 500, quantity: 2)], Quick).Single();
        Assert.Equal(2, plan.Sheets.Count);
        Assert.Equal(1, Assert.Single(plan.Unplaced).Quantity);
        Assert.Contains("Hết tấm", plan.Unplaced[0].Reason);
    }

    [Fact]
    public void Plan_FitsADensePieceThatJustFits()
    {
        var disc = Part("disc", Region.Circle(0, 0, 300));
        var plan = SheetNester.Plan([disc], [Sheet(620, 620)], Quick).Single();
        Assert.Empty(plan.Unplaced);
        AssertSound(plan.Sheets[0], Quick);
    }

    [Fact]
    public void Plan_FillsOffcutsBeforeANewSheet()
    {
        var notched = Region.Rectangle(0, 0, 700, 500).Subtract(Region.Rectangle(400, 250, 300, 250));
        var offcut = Offcut("T-001", notched);
        var parts = new[] { Part("l", LetterL(), 4) };
        var plan = SheetNester.Plan(parts, [Sheet(), offcut], Quick).Single();
        Assert.Empty(plan.Unplaced);
        var sheet = Assert.Single(plan.Sheets);
        Assert.Equal("T-001", sheet.Stock.OffcutId);
        AssertSound(sheet, Quick);
        foreach (var placed in sheet.Parts)
            Assert.True(placed.OnSheet().Offset(9.9).Subtract(notched).Area < 1, "Lies over the missing corner.");
    }

    [Fact]
    public void Plan_PutsTheRestOfTheOffcutsPiecesOnANewSheet()
    {
        var offcut = Offcut("T-002", Region.Rectangle(0, 0, 450, 450)) with { Outline = null };
        var square = Part("p", Region.Rectangle(0, 0, 200, 200), 7);
        var plan = SheetNester.Plan([square], [Sheet(), offcut], Quick).Single();
        Assert.Empty(plan.Unplaced);
        Assert.Equal(["T-002", null], plan.Sheets.Select(sheet => sheet.Stock.OffcutId));
        Assert.Equal([1, 2], plan.Sheets.Select(sheet => sheet.Number));
        Assert.Equal([4, 3], plan.Sheets.Select(sheet => sheet.Parts.Count));
        Assert.All(plan.Sheets, sheet => AssertSound(sheet, Quick));
    }

    [Fact]
    public void Plan_KeepsBrushedPiecesAsDrawn()
    {
        var tall = Part("tall", LetterL(300, 100), 6) with { MayTurn = false };
        var plan = SheetNester.Plan([tall, Part("o", OvalO(), 2)], [Sheet(1000, 800)], Quick).Single();
        Assert.Empty(plan.Unplaced);
        foreach (var placed in plan.Sheets.SelectMany(sheet => sheet.Parts).Where(part => part.Part.Id == "tall"))
            Assert.Equal(0, Math.Sin(placed.Radians / 2), 9);
        var lying = Part("bar", Region.Rectangle(0, 0, 100, 900)) with { MayTurn = false };
        var refused = SheetNester.Plan([lying], [Sheet(1000, 800)], Quick).Single();
        Assert.Contains("không xoay", Assert.Single(refused.Unplaced).Reason);
        Assert.Empty(SheetNester.Plan([lying with { MayTurn = true }], [Sheet(1000, 800)], Quick).Single().Unplaced);
    }

    [Fact]
    public void Plan_KeepsRoomForTheBit()
    {
        var settings = Quick with { ToolDiameterMm = 6, PartGapMm = 2, EdgeMarginMm = 0 };
        var plan = SheetNester.Plan([Part("star", Star(), 8)], [Sheet(700, 700)], settings).Single();
        foreach (var sheet in plan.Sheets)
        {
            Assert.Empty(LayoutCheck.Offenders(sheet, 6, 6));
            AssertSound(sheet, settings);
        }
    }

    [Fact]
    public void Plan_StopsSoonAfterCancel()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var parts = new[] { Part("o", OvalO(), 20), Part("l", LetterL(), 30), Part("star", Star(), 25) };
        var settings = Quick with { TimeLimit = TimeSpan.FromMinutes(2), SettleTime = TimeSpan.FromMinutes(1) };
        var clock = Stopwatch.StartNew();
        Assert.ThrowsAny<OperationCanceledException>(
            () => SheetNester.Plan(parts, [Sheet()], settings, token: cancel.Token));
        Assert.InRange(clock.Elapsed.TotalSeconds, 0, 5);
    }

    [Fact]
    public void Plan_LaysOutATenLetterSignInTime()
    {
        var parts = new List<CutPart>();
        foreach (var material in new[] { "mat", "day", "vien" })
        {
            for (var i = 0; i < 10; i++)
            {
                var size = 1 + i * 0.03;
                var letter = (i % 3) switch { 0 => OvalO(), 1 => LetterL(), _ => LetterO() };
                parts.Add(Part($"{material}-{i}", letter.Scale(size), 1, material));
                parts.Add(Part($"{material}-dau-{i}", Accent(30 + i), 1, material));
            }
        }
        var stock = new[] { Sheet(material: "mat"), Sheet(material: "day"), Sheet(material: "vien") };
        var clock = Stopwatch.StartNew();
        var plans = SheetNester.Plan(parts, stock, Quick);
        Assert.InRange(clock.Elapsed.TotalSeconds, 0, 3 * (Quick.TimeLimit.TotalSeconds + 4));
        Assert.All(plans, plan => Assert.True(plan.IsComplete));
        Assert.All(plans, plan => Assert.Single(plan.Sheets));
        Assert.All(plans, plan => AssertSound(plan.Sheets[0], Quick));
    }

    private static int Placed(IEnumerable<CutPlan> plans, CutPart part) =>
        plans.SelectMany(plan => plan.Sheets).SelectMany(sheet => sheet.Parts)
            .Count(placed => placed.Part.Id == part.Id);

    private static bool IsNear(Region shape, double center, double reach) =>
        shape.Paths.SelectMany(path => path)
            .All(p => (p.x - center) * (p.x - center) + (p.y - center) * (p.y - center) < reach * reach);

    /// <summary>
    /// Measures with areas instead of distances: pieces grown by half the gap may not share any, and
    /// grown by the margin may not leave the sheet.
    /// </summary>
    internal static void AssertSound(CutSheet sheet, NestSettings settings)
    {
        var half = Math.Max(settings.PartGapMm, settings.ToolDiameterMm) / 2 - 0.03;
        var margin = Math.Max(settings.EdgeMarginMm, settings.ToolDiameterMm) - 0.06;
        var table = Region.Rectangle(margin, margin, sheet.Stock.LengthMm - 2 * margin,
            sheet.Stock.WidthMm - 2 * margin);
        var shapes = sheet.Parts.Select(part => part.OnSheet()).ToList();
        var grown = shapes.Select(shape => shape.Offset(half)).ToList();
        for (var i = 0; i < shapes.Count; i++)
        {
            Assert.True(shapes[i].Subtract(table).Area < 0.01, $"{sheet.Parts[i].Part.Id} leaves the sheet.");
            for (var j = 0; j < i; j++)
            {
                Assert.True(grown[i].Intersect(grown[j]).Area < 0.05,
                    $"{sheet.Parts[i].Part.Id} and {sheet.Parts[j].Part.Id} are too close.");
            }
        }
    }

    private sealed class Notes(Action<NestProgressNote> then) : IProgress<NestProgressNote>
    {
        public void Report(NestProgressNote value) => then(value);
    }
}
