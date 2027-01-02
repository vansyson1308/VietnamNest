using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Tests.Pricing;

public class SignPricerTests
{
    private static readonly PriceBook Sample = SamplePrices.Create();

    /// <summary>
    /// A published example: five letters 30 cm high at 220,000, two 50 cm high at 400,000, a 33 A supply
    /// at 350,000 and 200,000 to 300,000 of wiring and timer.
    /// </summary>
    [Theory]
    [InlineData(200_000, 2_450_000)]
    [InlineData(300_000, 2_550_000)]
    public void Estimate_MatchesThePublishedCafeSign(long wiring, long expected)
    {
        var glyphs = SignSamples.Letters(("C", 200, 500), ("À", 200, 300), ("P", 200, 300), ("H", 200, 300),
            ("Ê", 200, 300), (" ", 80, 300), ("A", 200, 500), ("N", 200, 300));
        var build = SignSamples.Build(SignSamples.LitAcrylic, glyphs) with
        {
            Leds = new LedLayout { ModuleId = "led-7512-0.72", PitchMm = 50, PowerSupplies = [("nguon-12v33a", 1)] },
        };
        var estimate = SignPricer.Estimate(build, [], Sample, CustomerKind.Retail);
        var price = estimate.Prices.Single(price => price.Method == PriceMethod.Letter);
        Assert.Equal(2_250_000, price.AmountVnd);
        Assert.Equal("5 chữ cao 300 mm x 220.000 đ + 2 chữ cao 500 mm x 400.000 đ + nguồn 350.000 đ",
            price.Explanation);

        var quote = QuoteBuilder.ForSigns([new SignOffer(build, price)],
            [QuoteBuilder.Extra("Dây, rơ-le, hẹn giờ", wiring)], Sample with { VatPercent = null });
        Assert.Equal(expected, quote.TotalVnd);
    }

    /// <summary>Two letters 30 cm high: 220,000 each, and 158,000 each for another shop.</summary>
    [Fact]
    public void Reprice_Keeps_The_Cost_And_Takes_The_Other_List()
    {
        var build = SignSamples.Build(SignSamples.LitAcrylic, SignSamples.Letters(("A", 200, 300), ("N", 200, 300)));
        var retail = SignPricer.Estimate(build, [], Sample, CustomerKind.Retail);
        var trade = SignPricer.Reprice(build, retail.Cost, Sample, CustomerKind.Trade);
        Assert.Equal(440_000, retail.Prices.Single(price => price.Method == PriceMethod.Letter).AmountVnd);
        Assert.Equal(316_000, trade.Prices.Single(price => price.Method == PriceMethod.Letter).AmountVnd);
        Assert.Equal(retail.Cost.TotalVnd, trade.Prices[0].CostVnd);
    }

    [Fact]
    public void ForSigns_Names_The_Color_Only_When_One_Was_Picked()
    {
        var build = SignSamples.Build(SignSamples.LitAcrylic, SignSamples.Letters(("A", 200, 300)));
        var price = SignPricer.Estimate(build, [], Sample, CustomerKind.Retail).Prices[0];
        var red = build with { Spec = build.Spec with { FaceColor = "đỏ" } };
        Assert.DoesNotContain("màu", Describe(build));
        Assert.Contains(", mặt màu đỏ,", Describe(red));

        string Describe(SignBuild sign) =>
            QuoteBuilder.ForSigns([new SignOffer(sign, price)], [], Sample).Lines[0].Description;
    }

    /// <summary>
    /// A published rooftop sign: 14.8 m² of face and 68.5 m of outline 0.2 m deep at 4.2 million, 1,200
    /// modules, five supplies, and the steel, anchors and work listed one by one.
    /// </summary>
    [Fact]
    public void Estimate_MatchesThePublishedRooftopSign()
    {
        var prices = new PriceBook
        {
            LedModules = [Led(14_500)],
            PowerSupplies = [Supply(650_000)],
            RetailSigns = [new SignPrices { ConstructionId = "lon", PerDevelopedSquareMeterVnd = 4_200_000 }],
        };
        var letters = "IKDVIETNAM".Select(letter => (letter.ToString(), 740.0, 2000.0)).ToArray();
        var build = SignSamples.Build("lon", SignSamples.Letters(letters)) with
        {
            Returns = [new ReturnStrip { Name = "Thành", Glyph = 0, LengthMm = 68_500, HeightMm = 200 }],
            Leds = new LedLayout
            {
                ModuleId = "led",
                PitchMm = 110,
                Positions = Enumerable.Repeat(new LedPosition(0, 0, 0, 0), 1200).ToList(),
                PowerSupplies = [("nguon", 5)],
            },
        };
        var price = SignPricer.Estimate(build, [], prices, CustomerKind.Retail).Prices
            .Single(price => price.Method == PriceMethod.DevelopedArea);
        Assert.Equal(140_350_000, price.AmountVnd);

        var steel = new QuoteLine { Description = "Khung thép", Unit = "kg", Quantity = 740, UnitPriceVnd = 48_000 };
        long[] rest = [7_200_000, 2_800_000, 6_500_000, 4_200_000, 27_000_000];
        var quote = QuoteBuilder.ForSigns([new SignOffer(build, price)],
            [steel, .. rest.Select(amount => QuoteBuilder.Extra("Hạng mục", amount))], prices);
        Assert.Equal(223_570_000, quote.TotalVnd);
    }

    [Fact]
    public void Cost_TakesTheSignApart()
    {
        var cost = SignPricer.Cost(SmallSign(1), [], RoundNumbers());
        // 0.06 m² and 15% waste at 1,000,000; 1 m of 50 mm coil; 4 modules; one supply; one letter.
        Assert.Equal(69_000, Amount(cost, CostGroup.Sheet));
        Assert.Equal(18_000, Amount(cost, CostGroup.Return));
        Assert.Equal(4_800, Amount(cost, CostGroup.Led));
        Assert.Equal(90_000, Amount(cost, CostGroup.Power));
        // 1 m at 0.9 m/min and a 0.5 s pierce, times 1.3, at 180,000 an hour: 4,366.
        Assert.Equal(15_000 + 4_366, Amount(cost, CostGroup.Work));
        Assert.Equal(201_166, cost.DirectVnd);
        // 15% of the work alone: sheets, coil and lamps are only passed on.
        Assert.Equal(2_905, cost.OverheadVnd);
        Assert.Equal(204_071, cost.TotalVnd);
        Assert.True(cost.IsComplete);
    }

    [Fact]
    public void Estimate_AsksForTheMarginOverCost()
    {
        var price = SignPricer.Estimate(SmallSign(1), [], RoundNumbers(), CustomerKind.Retail).Prices.Single();
        Assert.Equal(PriceMethod.CostPlusMargin, price.Method);
        Assert.Equal(292_000, price.AmountVnd);
        Assert.Equal(PriceVerdict.Good, price.Verdict);
    }

    [Theory]
    [InlineData(9_000_000, PriceVerdict.Good)]
    [InlineData(4_500_000, PriceVerdict.BelowTarget)]
    [InlineData(1_000_000, PriceVerdict.Loss)]
    public void Estimate_FlagsPricesThatDoNotEarnEnough(long perSquareMeter, PriceVerdict expected)
    {
        var prices = RoundNumbers() with
        {
            RetailSigns = [new SignPrices { ConstructionId = "thu", PerSquareMeterVnd = perSquareMeter }],
        };
        var price = SignPricer.Estimate(SmallSign(1), [], prices, CustomerKind.Retail).Prices[0];
        Assert.Equal(perSquareMeter * 6 / 100, price.AmountVnd);
        Assert.Equal(expected, price.Verdict);
    }

    [Theory]
    [InlineData(703_980, "Lãi 296.020 đ (29.6%), dưới mức 30%")]
    [InlineData(700_100, "Lãi 299.900 đ (29.9%), dưới mức 30%")]
    [InlineData(700_000, "Lãi 300.000 đ (30%)")]
    [InlineData(810_000, "Lãi 190.000 đ (19%), dưới mức 30%")]
    public void VerdictText_Never_Contradicts_Itself(long cost, string expected) => Assert.Equal(expected,
        new SellingPrice
        {
            Method = PriceMethod.Own,
            Name = "",
            Explanation = "",
            UnitVnd = 1_000_000,
            CostVnd = cost,
            TargetMarginPercent = 30,
        }.VerdictText);

    [Fact]
    public void Estimate_MultipliesByTheNumberOfSigns()
    {
        var one = SignPricer.Estimate(SmallSign(1), [], RoundNumbers(), CustomerKind.Retail);
        var three = SignPricer.Estimate(SmallSign(3), [], RoundNumbers(), CustomerKind.Retail);
        Assert.InRange(three.Cost.TotalVnd, one.Cost.TotalVnd * 3 - 5, one.Cost.TotalVnd * 3 + 5);
        Assert.Equal(876_000, three.Prices[0].AmountVnd);
    }

    [Fact]
    public void Estimate_ShowsTheWaysSideBySide()
    {
        var glyphs = SignSamples.Letters(("A", 250, 300), ("B", 250, 300));
        var prices = SignPricer.Estimate(SignSamples.Build(SignSamples.LitAcrylic, glyphs), [], Sample,
            CustomerKind.Retail).Prices;
        // 0.55 x 0.3 m at 2,200,000; 60 cm at 12,000; two letters at 220,000.
        Assert.Equal(new long[] { 363_000, 720_000, 440_000 },
            prices.Take(3).Select(price => price.AmountVnd).ToArray());
        var trade = SignPricer.Estimate(SignSamples.Build(SignSamples.LitAcrylic, glyphs), [], Sample,
            CustomerKind.Trade).Prices;
        Assert.All(prices.Zip(trade).Take(3),
            pair => Assert.InRange((double)pair.Second.AmountVnd / pair.First.AmountVnd, 0.69, 0.76));
    }

    [Fact]
    public void Estimate_LeavesOutLetterPricesItHasNoTierFor()
    {
        var build = SignSamples.Build(SignSamples.LitAcrylic, SignSamples.Letters(("A", 900, 2000)));
        var estimate = SignPricer.Estimate(build, [], Sample, CustomerKind.Retail);
        Assert.DoesNotContain(estimate.Prices, price => price.Method == PriceMethod.Letter);
        Assert.Contains(estimate.Notices, notice => notice.Text.Contains("2000 mm"));
    }

    [Fact]
    public void Estimate_AddsTheBackgroundPanel()
    {
        var build = SignSamples.Build(SignSamples.LitAcrylic, SignSamples.Letters(("A", 1000, 300)));
        build = build with { Spec = build.Spec with { Panel = new PanelSpec(2000, 1000, "alu-3") } };
        var price = SignPricer.Estimate(build, [], Sample, CustomerKind.Retail).Prices[0];
        Assert.Equal(300 * 2_200 + 2 * 600_000, price.AmountVnd);
    }

    // The notice made a shop add the frame a second time.
    [Fact]
    public void Cost_SaysTheFrameIsMissingOnlyWhenItIs()
    {
        var build = SignSamples.Build(SignSamples.LitAcrylic, SignSamples.Letters(("A", 1000, 300)));
        build = build with { Spec = build.Spec with { Panel = new PanelSpec(2000, 1000, "alu-3") } };
        var counted = SignPricer.Cost(build, [], Sample, SheetCharge.UsedArea);
        Assert.Contains(counted.Lines, line => line.Name.Contains("Khung sắt") && line.AmountVnd == 2 * 120_000);
        Assert.DoesNotContain(counted.Notices, notice => notice.Text.Contains("khung sắt"));
        var without = Sample with { Work = Sample.Work.Where(rate => rate.Id != "khung-nen").ToList() };
        Assert.Contains(SignPricer.Cost(build, [], without, SheetCharge.UsedArea).Notices,
            notice => notice.Text.Contains("chưa có khung sắt"));
    }

    [Fact]
    public void Cost_ChargesWholeSheetsWhenAsked()
    {
        var build = SmallSign(1);
        var plan = SignSamples.WholeSheetPlan("mica", 2, 2_976_800, build.Parts[0]);
        var cost = SignPricer.Cost(build, [plan], RoundNumbers(), SheetCharge.WholeSheets);
        Assert.Equal(2 * 2_976_800, Amount(cost, CostGroup.Sheet));
    }

    [Fact]
    public void Cost_CountsStripsCutFromASheetOnce()
    {
        var prices = Sample with { WastePercent = 0 };
        var build = SignSamples.Build(SignSamples.LitAcrylic, SignSamples.Letters(("A", 200, 300)));
        var construction = build.Spec.Construction with { ReturnMaterialId = "thanh-formex-5" };
        build = build with
        {
            Spec = build.Spec with { Construction = construction },
            Returns = [new ReturnStrip { Name = "Thành", Glyph = 0, LengthMm = 1000, HeightMm = 50 }],
        };
        var apart = SignPricer.Cost(build, [], prices);
        var withStrip = SignPricer.Cost(build with { Parts = [SignSamples.Part("formex-5", 1000, 50)] }, [], prices);
        // 0.05 m² of a 135,000 sheet of 2.9768 m².
        Assert.Equal(2_268, Amount(apart, CostGroup.Return));
        Assert.Equal(2_268, Amount(withStrip, CostGroup.Sheet));
        Assert.Equal(0, Amount(withStrip, CostGroup.Return));
    }

    [Fact]
    public void Cost_SaysWhatItCouldNotPrice()
    {
        var build = SmallSign(1) with { Parts = [SignSamples.Part("khong-co", 100, 100)] };
        var estimate = SignPricer.Estimate(build, [], RoundNumbers(), CustomerKind.Retail);
        Assert.False(estimate.Cost.IsComplete);
        Assert.False(estimate.Prices[0].CostIsComplete);
        Assert.Contains(estimate.Notices, notice => notice.Text.Contains("khong-co"));
    }

    [Fact]
    public void Count_TakesALetterWithMarksAsOne()
    {
        // The first is one character, the second E with two loose marks.
        var artwork = new SignArtwork(SignSamples.Letters(("Ế", 10, 10), ("E\u0302\u0301", 10, 10), ("\u0301", 1, 1),
            (" ", 10, 10), (".", 1, 1), ("&", 10, 10), ("7", 10, 10)));
        Assert.Equal(4, SignLetters.Count(artwork));
    }

    /// <summary>One letter 200 x 300 mm with a face, coil sides, four modules and a supply.</summary>
    private static SignBuild SmallSign(int quantity)
    {
        var build = SignSamples.Build("thu", SignSamples.Letters(("I", 200, 300)), quantity);
        return build with
        {
            Spec = build.Spec with { Construction = build.Spec.Construction with { ReturnMaterialId = "cuon" } },
            Parts = [SignSamples.Part("mica", 200, 300)],
            Returns = [new ReturnStrip { Name = "Thành", Glyph = 0, LengthMm = 1000, HeightMm = 45 }],
            Leds = new LedLayout
            {
                ModuleId = "led",
                PitchMm = 50,
                Positions = Enumerable.Repeat(new LedPosition(0, 0, 0, 0), 4).ToList(),
                PowerSupplies = [("nguon", 1)],
            },
        };
    }

    private static PriceBook RoundNumbers() => new()
    {
        Materials =
        [
            new SheetMaterial
            {
                Id = "mica",
                Name = "Mica",
                Family = MaterialFamily.Acrylic,
                ThicknessMm = 3,
                Sizes = [new SheetSize(1220, 2440, 2_976_800)],
            },
        ],
        Returns =
            [new ReturnMaterial { Id = "cuon", Name = "Cuộn", Heights = [new(40, 1), new(50, 18_000), new(60, 1)] }],
        LedModules = [Led(1_200)],
        PowerSupplies = [Supply(90_000)],
        Work =
        [
            new WorkRate("rap", "Ráp", RateUnit.PerLetter, 15_000),
            new WorkRate("may", "Giờ máy", RateUnit.PerHour, 180_000),
        ],
        CutRates =
        [
            new CutRate
            {
                Family = MaterialFamily.Acrylic,
                ThicknessMm = 3,
                MetersPerMinute = 0.9,
                PierceSeconds = 0.5,
            },
        ],
        WastePercent = 15,
        OverheadPercent = 15,
        TargetMarginPercent = 30,
    };

    private static LedModule Led(long price) =>
        new() { Id = "led", Name = "LED", LengthMm = 75, WidthMm = 12, Watts = 1.2, PriceVnd = price };

    private static PowerSupply Supply(long price) =>
        new() { Id = "nguon", Name = "Nguồn", RatedWatts = 400, UsableWatts = 320, PriceVnd = price };

    private static long Amount(SignCost cost, CostGroup group) =>
        cost.Lines.Where(line => line.Group == group).Sum(line => line.AmountVnd);
}
