using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Tests.Pricing;

public class LaserPricerTests
{
    private static readonly PriceBook Sample = SamplePrices.Create();

    /// <summary>
    /// Ten plates 200 x 100 mm with a 40 mm square hole in 3 mm steel. Each has 0.76 m of cut, two
    /// pierces and 18,400 mm²: 7.6 m at 6,000 and 20 pierces at 500. With 15% waste they weigh 4.98 kg.
    /// </summary>
    [Fact]
    public void Estimate_PricesOnePlateByHand()
    {
        var estimate = LaserPricer.Estimate(Job(SheetCharge.UsedArea, Plate("thep-3", 10)), [], Sample);
        Assert.True(estimate.IsPriced);
        Assert.Equal(new long[] { 45_600, 10_000, 82_170 }, estimate.Lines.Select(line => line.AmountVnd).ToArray());
        Assert.Equal(new[] { 7.6, 20, 4.98 }, estimate.Lines.Select(line => line.Quantity).ToArray());

        var item = estimate.Items.Single();
        Assert.Equal(0.76, item.CutMeters, 6);
        Assert.Equal(2, item.Pierces);
        Assert.Equal<long?>(5_560, item.CuttingVnd);
        // 18,400 mm² x 3 mm x 7.85 g/cm³.
        Assert.Equal(0.43332, item.WeightKg, 5);

        // 7.6 m at 3.75 m/min plus 20 x 0.5 s, times 1.3.
        Assert.Equal(171.08 / 3600, estimate.MachineHours!.Value, 6);
        // 250,000 an hour and 50,000 for taking the job in, then 30% overhead; the steel costs 15,000 a
        // kilogram and carries no overhead.
        Assert.Equal(15_445 + 65_000, estimate.Lines[0].CostVnd);
        Assert.Equal(74_748, estimate.Lines[2].CostVnd);

        var quote = QuoteBuilder.ForLaser(estimate, [], Sample);
        Assert.Equal(62_230, quote.Lines[^1].AmountVnd);
        Assert.Equal(200_000, quote.BeforeTaxVnd);
        Assert.Equal(220_000, quote.TotalVnd);
    }

    [Fact]
    public void Estimate_ChargesEverySheetOpened()
    {
        var plate = Plate("thep-3", 10);
        var plan = SheetPlan(plate, sheets: 2, price: 0);
        var estimate = LaserPricer.Estimate(Job(SheetCharge.WholeSheets, plate), [plan], Sample);
        var line = estimate.Lines[^1];
        // 1250 x 2500 x 3 mm weighs 73.59375 kg: 1,103,906 a sheet, sold 10% higher.
        Assert.Equal((2.0, 1_214_297L), (line.Quantity, line.UnitPriceVnd));
        Assert.Equal("tấm", line.Unit);
        Assert.Equal(2_207_812, line.CostVnd);
    }

    /// <summary>A whole sheet sold at 10% over its cost must never show a loss, whatever the discount.</summary>
    [Fact]
    public void ForLaser_TakesTheDiscountOffTheCuttingOnly()
    {
        var plate = Plate("thep-3", 200);
        var estimate = LaserPricer.Estimate(Job(SheetCharge.WholeSheets, plate), [SheetPlan(plate, 3, 0)], Sample);
        var quote = QuoteBuilder.ForLaser(estimate, [], Sample);
        // 152 m at 6,000 and 400 pierces at 500 reach the first 1,000,000: 7.5%.
        Assert.Equal(1_112_000, estimate.CuttingVnd);
        Assert.Equal((7.5, 83_400L), (quote.DiscountPercent, quote.DiscountVnd));
        Assert.Equal(1_112_000 + 3 * 1_214_297 - 83_400, quote.BeforeTaxVnd);
        Assert.Equal("Chiết khấu 7.5% tiền cắt", QuoteBuilder.DiscountName(quote));
        Assert.True(quote.BeforeTaxVnd > quote.Lines.Sum(line => line.CostVnd));
    }

    /// <summary>The customer pays 82,170 for the area used while a sheet of 1,103,906 was opened.</summary>
    [Fact]
    public void Estimate_WarnsWhenTheSheetCostsMoreThanTheCustomerPays()
    {
        var plate = Plate("thep-3", 10);
        var plan = SheetPlan(plate, 1, 0);
        var estimate = LaserPricer.Estimate(Job(SheetCharge.UsedArea, plate), [plan], Sample);
        Assert.Equal((82_170L, 1_103_906L), (estimate.Lines[^1].AmountVnd, estimate.Lines[^1].CostVnd));
        Assert.Contains(estimate.Notices, notice => notice.Text.Contains("khách chỉ trả 82.170 đ"));

        var leftover = new OffcutProposal
        {
            MaterialId = "thep-3",
            SheetNumber = 1,
            OnSheet = Region.Rectangle(0, 0, 2200, 1250),
            ValueVnd = 1_050_000,
        };
        var kept = LaserPricer.Estimate(Job(SheetCharge.UsedArea, plate), [plan], Sample, [leftover]);
        Assert.Equal(53_906, kept.Lines[^1].CostVnd);
        Assert.DoesNotContain(kept.Notices, notice => notice.Text.Contains("khách chỉ trả"));
    }

    [Fact]
    public void Estimate_LeavesSheetsOutWhenTheCustomerBringsThem()
    {
        var estimate = LaserPricer.Estimate(Job(SheetCharge.CustomerSupplied, Plate("thep-3", 10)), [], Sample);
        Assert.Equal(55_600, estimate.Lines.Sum(line => line.AmountVnd));
    }

    [Fact]
    public void Estimate_AddsRushToTheCuttingOnly()
    {
        var job = Job(SheetCharge.UsedArea, Plate("thep-3", 10)) with { Rush = true };
        var estimate = LaserPricer.Estimate(job, [], Sample);
        Assert.Equal(11_120, estimate.Lines.Single(line => line.Description.StartsWith("Lấy gấp")).AmountVnd);
    }

    [Theory]
    [InlineData("thep-4", 8_000, 675)]
    [InlineData("thep-14", 24_000, 2_400)]
    public void Estimate_InterpolatesAndSaysSo(string material, long perMeter, long perPierce)
    {
        var estimate = LaserPricer.Estimate(Job(SheetCharge.UsedArea, Plate(material, 1)), [], Sample);
        Assert.Equal(perMeter, estimate.Lines[0].UnitPriceVnd);
        Assert.Equal(perPierce, estimate.Lines[1].UnitPriceVnd);
        Assert.Contains(estimate.Notices, notice => notice.Level == NoticeLevel.Warning);
        Assert.True(estimate.IsPriced);
    }

    [Fact]
    public void Estimate_NeverInventsAPriceOutsideTheTable()
    {
        var thick = Sample.Material("thep-20")! with { Id = "thep-25", Name = "Thép 25 mm", ThicknessMm = 25 };
        var prices = Sample with { Materials = [.. Sample.Materials, thick] };
        var estimate = LaserPricer.Estimate(Job(SheetCharge.UsedArea, Plate("thep-25", 1)), [], prices);
        Assert.False(estimate.IsPriced);
        Assert.Null(estimate.Items[0].CuttingVnd);
        Assert.Null(estimate.MachineHours);
        Assert.DoesNotContain(estimate.Lines, line => line.Unit == "m");
        Assert.Contains(estimate.Notices, notice => notice.Text.Contains("từ 0.5 đến 20 mm"));
    }

    [Fact]
    public void Estimate_ReportsASheetWithoutAPrice()
    {
        var estimate = LaserPricer.Estimate(Job(SheetCharge.UsedArea, Plate("mdf-5", 1)), [], Sample);
        Assert.False(estimate.IsPriced);
        Assert.Contains(estimate.Notices, notice => notice.Text.StartsWith("Chưa có giá tấm MDF 5 mm"));
    }

    [Fact]
    public void Estimate_LeavesTimeUnknownWithoutASpeed()
    {
        var estimate = LaserPricer.Estimate(Job(SheetCharge.UsedArea, Plate("inox-304-no1-12", 1)), [], Sample);
        Assert.Null(estimate.MachineHours);
        Assert.False(estimate.CostIsComplete);
        Assert.True(estimate.IsPriced);
    }

    [Fact]
    public void Estimate_ReportsPartsLeftOffTheSheets()
    {
        var plate = Plate("thep-3", 1);
        var plan = SheetPlan(plate, 1, 1_000_000) with { Unplaced = [new UnplacedPart(ToPart(plate), 1, "Hết tấm")] };
        Assert.False(LaserPricer.Estimate(Job(SheetCharge.WholeSheets, plate), [plan], Sample).IsPriced);
    }

    [Fact]
    public void Estimate_MentionsEngravingItDoesNotPrice()
    {
        var plate = Plate("thep-3", 2) with
        {
            Marks = [new MarkPath([new PointD(0, 0), new PointD(300, 400)], false)],
        };
        var estimate = LaserPricer.Estimate(Job(SheetCharge.UsedArea, plate), [], Sample);
        Assert.Contains(estimate.Notices, notice => notice.Text.StartsWith("Có 1 m đường khắc"));
    }

    [Theory]
    [InlineData(499_999, 0)]
    [InlineData(500_000, 5)]
    [InlineData(1_499_999, 7.5)]
    [InlineData(9_000_000, 12.5)]
    public void DiscountFor_TakesTheHighestTierReached(long subtotal, double expected) =>
        Assert.Equal(expected, QuoteBuilder.DiscountFor(subtotal, subtotal, Sample));

    [Fact]
    public void DiscountFor_NeverGoesBelowTheMinimumJob() =>
        Assert.Equal(0, QuoteBuilder.DiscountFor(500_000, 500_000, Sample with { MinimumJobVnd = 490_000 }));

    private static LaserJob Job(SheetCharge charge, params LaserItem[] items) =>
        new() { Items = items, SheetCharge = charge };

    private static LaserItem Plate(string material, int quantity) => new()
    {
        Name = "Tấm đế",
        Shape = Region.Rectangle(0, 0, 200, 100).Subtract(Region.Rectangle(80, 30, 40, 40)),
        MaterialId = material,
        Quantity = quantity,
    };

    private static CutPart ToPart(LaserItem item) =>
        new() { Id = item.Name, Name = item.Name, Shape = item.Shape, MaterialId = item.MaterialId };

    private static CutPlan SheetPlan(LaserItem item, int sheets, long price)
    {
        var stock = new SheetStock
        {
            Id = "1250x2500",
            Name = "1250 x 2500",
            MaterialId = item.MaterialId,
            LengthMm = 2500,
            WidthMm = 1250,
            PriceVnd = price,
        };
        var cut = Enumerable.Range(1, sheets)
            .Select(number => new CutSheet(number, stock, [new PlacedPart(ToPart(item), 10, 10, 0)]));
        return new CutPlan(item.MaterialId, cut.ToList(), []);
    }
}
