using System.Text.Json;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Documents;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Tests.Documents;

namespace VietnamNest.Shop.Tests.Pricing;

/// <summary>A hundred quotes that quotes.py worked out on its own, held against the app and the printed paper.</summary>
public class QuotesByHandTests
{
    private static readonly PriceBook Sample = SamplePrices.Create();
    private static readonly string Folder = Path.Combine(Importing.Sample.Repository, "tests",
        "VietnamNest.Shop.Tests", "Pricing");

    private static readonly IReadOnlyList<Case> Cases = JsonSerializer.Deserialize<List<Case>>(
        File.ReadAllText(Path.Combine(Folder, "quotes.json")), JsonSerializerOptions.Web)!;

    private sealed record Piece(string Material, int Count, double Width, double Height, double[][]? Holes);

    private sealed record Sheets(string Material, double Width, double Length, int Count);

    private sealed record Leftover(string Material, long Value);

    private sealed record Case
    {
        public required string Name { get; init; }
        public required string Kind { get; init; }
        public int? Vat { get; init; }
        public JsonElement[][] Extras { get; init; } = [];

        // A cutting job.
        public string Charge { get; init; } = "";
        public bool Rush { get; init; }
        public long Minimum { get; init; }
        public double Waste { get; init; }
        public Piece[] Items { get; init; } = [];
        public Sheets[] Sheets { get; init; } = [];
        public Leftover[] Kept { get; init; } = [];

        // A sign.
        public string Construction { get; init; } = "";
        public double[][] Letters { get; init; } = [];
        public double Depth { get; init; }
        public Piece[] Parts { get; init; } = [];
        public double[] Returns { get; init; } = [];
        public int Leds { get; init; }
        public JsonElement[][] Supplies { get; init; } = [];
        public string Method { get; init; } = "";
        public bool Trade { get; init; }
        public int Copies { get; init; }
        public double[]? Panel { get; init; }

        // What comes out.
        public long[] Lines { get; init; } = [];
        public double DiscountPercent { get; init; }
        public long Discount { get; init; }
        public long BeforeTax { get; init; }
        public long Tax { get; init; }
        public long Total { get; init; }
        public string Words { get; init; } = "";
        public double Cost { get; init; }

        public IReadOnlyList<QuoteLine> Typed => Extras.Select(extra => QuoteBuilder.Extra(extra[0].GetString()!,
            extra[1].GetInt64(), extra[2].GetInt64())).ToList();
    }

    public static TheoryData<string> Names
    {
        get
        {
            var names = new TheoryData<string>();
            foreach (var item in Cases)
                names.Add(item.Name);
            return names;
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Quote_Agrees_With_The_Hand_Calculation_To_The_Dong(string name)
    {
        var wanted = Cases.Single(item => item.Name == name);
        var quote = wanted.Kind == "sign" ? Sign(wanted) : Laser(wanted);

        Assert.Equal(wanted.Lines, quote.Lines.Select(line => line.AmountVnd));
        Assert.Equal((wanted.DiscountPercent, wanted.Discount), (quote.DiscountPercent, quote.DiscountVnd));
        Assert.Equal((wanted.BeforeTax, wanted.Tax, wanted.Total), (quote.BeforeTaxVnd, quote.VatVnd, quote.TotalVnd));
        Assert.Equal(wanted.Words, VietnameseMoney.InWords(quote.TotalVnd));

        // Each line's cost is rounded to the dong on its own.
        Assert.InRange(quote.CostVnd - wanted.Cost, -5, 5);
        AssertPrinted(wanted, quote);
    }

    private static void AssertPrinted(Case wanted, Quote quote)
    {
        var order = DocumentSamples.Order() with { Quote = quote, Number = "BG-2701-004" };
        var file = Keep(wanted.Name);
        ShopDocuments.WriteQuote(order, DocumentSamples.Workshop, [], file);
        var text = string.Join(' ', PdfProbe.Open(file).Select(page => page.AllText)).Replace('\n', ' ');
        foreach (var amount in wanted.Lines)
            Assert.Contains($" {VietnameseMoney.Format(amount)} ", text);
        Assert.Contains($"TỔNG CỘNG {VietnameseMoney.Format(wanted.Total)} ", text);
        Assert.Contains($"Bằng chữ: {wanted.Words}.", text);
        if (wanted.Discount > 0)
            Assert.Contains($" {VietnameseMoney.Format(-wanted.Discount)} ", text);
        if (wanted.Vat is { } percent)
            Assert.Contains($"VAT {percent}% {VietnameseMoney.Format(wanted.Tax)} ", text);
        else
            Assert.Contains("Giá không tách VAT.", text);
        if (Output is null)
            File.Delete(file);
    }

    /// <summary>Where a run leaves the papers for someone to look at.</summary>
    private static readonly string? Output = Environment.GetEnvironmentVariable("SHOP_PAPERS");

    private static string Keep(string name)
    {
        var folder = Output is null ? Path.GetTempPath() : Path.Combine(Output, "quotes");
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, Output is null ? $"{Guid.NewGuid():N}.pdf" : $"{name}.pdf");
    }

    private static Quote Laser(Case wanted)
    {
        var prices = Sample with
        {
            VatPercent = wanted.Vat,
            MinimumJobVnd = wanted.Minimum,
            WastePercent = wanted.Waste,
        };
        var job = new LaserJob
        {
            Items = wanted.Items.Select(ToItem).ToList(),
            Rush = wanted.Rush,
            SheetCharge = wanted.Charge switch
            {
                "whole" => SheetCharge.WholeSheets,
                "used" => SheetCharge.UsedArea,
                _ => SheetCharge.CustomerSupplied,
            },
        };
        var plans = wanted.Sheets.GroupBy(sheet => sheet.Material).Select(PlanFor).ToList();
        var kept = wanted.Kept.Select(piece => new OffcutProposal
        {
            MaterialId = piece.Material,
            SheetNumber = 1,
            OnSheet = Region.Rectangle(0, 0, 1000, 1000),
            ValueVnd = piece.Value,
        }).ToList();
        var estimate = LaserPricer.Estimate(job, plans, prices, kept);
        Assert.True(estimate.IsPriced);
        return QuoteBuilder.ForLaser(estimate, wanted.Typed, prices);
    }

    private static LaserItem ToItem(Piece piece, int number)
    {
        // Holes in a row along the middle, a millimeter apart.
        var shape = Region.Rectangle(0, 0, piece.Width, piece.Height);
        var x = 1.0;
        foreach (var hole in piece.Holes ?? [])
        {
            shape = shape.Subtract(Region.Rectangle(x, 1, hole[0], hole[1]));
            x += hole[0] + 1;
        }
        Assert.Equal(1 + (piece.Holes?.Length ?? 0), shape.Paths.Count);
        return new LaserItem
        {
            Name = $"Chi tiết {number + 1}",
            Shape = shape,
            MaterialId = piece.Material,
            Quantity = piece.Count,
        };
    }

    private static CutPlan PlanFor(IGrouping<string, Sheets> group)
    {
        var part = new CutPart
        {
            Id = "a",
            Name = "a",
            Shape = Region.Rectangle(0, 0, 50, 50),
            MaterialId = group.Key,
        };
        var number = 0;
        var sheets = group.SelectMany(size => Enumerable.Repeat(size, size.Count)).Select(size => new CutSheet(++number,
            new SheetStock
            {
                Id = $"{size.Width}x{size.Length}",
                Name = "Tấm nguyên",
                MaterialId = group.Key,
                LengthMm = size.Length,
                WidthMm = size.Width,
                PriceVnd = Sample.Material(group.Key)!.PriceOf(Sample.Material(group.Key)!.Sizes
                    .Single(own => own.WidthMm == size.Width && own.LengthMm == size.Length)),
            }, [new PlacedPart(part, 10, 10, 0)])).ToList();
        return new CutPlan(group.Key, sheets, []);
    }

    private static Quote Sign(Case wanted)
    {
        var letters = SignSamples.Letters(wanted.Letters.Select(size => ("A", size[0], size[1])).ToArray());
        var build = SignSamples.Build(wanted.Construction, letters, wanted.Copies) with
        {
            ReturnDepthMm = wanted.Depth,
            Parts = wanted.Parts.Select(part =>
                SignSamples.Part(part.Material, part.Width, part.Height, part.Count)).ToList(),
            Returns = wanted.Returns.Select((length, i) =>
                new ReturnStrip { Name = "Thành", Glyph = i, LengthMm = length, HeightMm = wanted.Depth }).ToList(),
            Leds = wanted.Leds == 0 ? null : new LedLayout
            {
                ModuleId = "led-7512-0.72",
                PitchMm = 50,
                Positions = Enumerable.Repeat(new LedPosition(0, 0, 0, 0), wanted.Leds).ToList(),
                PowerSupplies = wanted.Supplies.Select(supply =>
                    (supply[0].GetString()!, supply[1].GetInt32())).ToList(),
            },
        };
        build = build with
        {
            Spec = build.Spec with
            {
                Construction = SignConstructions.Defaults(Sample).Single(kind => kind.Id == wanted.Construction),
                Panel = wanted.Panel is [var width, var height] ? new PanelSpec(width, height, "alu-3") : null,
            },
        };
        var prices = Sample with { VatPercent = wanted.Vat };
        var estimate = SignPricer.Estimate(build, [], prices,
            wanted.Trade ? CustomerKind.Trade : CustomerKind.Retail);
        var method = wanted.Method switch
        {
            "m2" => PriceMethod.SquareMeter,
            "cm" => PriceMethod.Centimeter,
            "letter" => PriceMethod.Letter,
            _ => PriceMethod.CostPlusMargin,
        };
        Assert.True(estimate.Cost.IsComplete, string.Join("\n", estimate.Cost.Notices.Select(notice => notice.Text)));
        return QuoteBuilder.ForSigns([new SignOffer(build, estimate.Prices.Single(price => price.Method == method))],
            wanted.Typed, prices);
    }
}
