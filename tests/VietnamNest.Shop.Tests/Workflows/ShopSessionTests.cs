using System.Diagnostics;
using VietnamNest.Shop.Cutting.Export;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Storage;
using VietnamNest.Shop.Workflows;

namespace VietnamNest.Shop.Tests.Workflows;

[Collection(TimedTests.Name)]
public sealed class ShopSessionTests : IDisposable
{
    private static readonly Customer Retail = new();

    private readonly ShopFloor floor = new();

    private ShopSession Session => floor.Session;

    public void Dispose() => floor.Dispose();

    private Task<JobLayout> LayOut(params SignSpec[] signs) => LayOut(signs, null);

    private Task<JobLayout> LayOut(SignSpec[] signs, LaserJob? laser) =>
        Session.LayOutAsync(signs, laser, Retail, ShopFloor.Quick, null, default);

    private Order Save(JobLayout layout) => Session.Orders.Create(new Order
    {
        Id = "",
        Number = "",
        Signs = layout.Signs.Select(sign => sign.Spec).ToList(),
        Quote = Session.QuoteFor(layout, [], []),
    });

    [Fact]
    public async Task Order_Goes_From_Text_To_Cut_Files_And_Shelf()
    {
        var spec = ShopFloor.Sign("mica-sang-formex", ("ẤN", 300));
        var draft = Session.DraftSign(spec, Retail);
        Assert.Equal(["Ấ", "N"], draft.Build.Artwork.Glyphs.Select(glyph => glyph.Text));
        Assert.Contains(draft.Build.Parts, part => part.Name.Contains("dấu sắc"));

        var layout = await LayOut(spec);
        OrderChecks.HoldsEveryPiece(layout);
        OrderChecks.IsLitAndPriced(Assert.Single(layout.Signs));
        OrderChecks.ExportsRight(Session, layout);

        var order = Save(layout);
        Assert.True(order.Quote.TotalVnd > 0);
        Assert.NotEmpty(layout.Offcuts);
        var cut = Session.MarkCut(order, layout, layout.Offcuts);
        Assert.Equal(OrderStatus.Cut, cut.Status);
        Assert.Equal(layout.Offcuts.Count, Session.Offcuts.Load().Value.Items.Count);
        var back = Session.UndoCut(cut);
        Assert.Equal(OrderStatus.InProduction, back.Status);
        Assert.Empty(Session.Offcuts.Load().Value.Items);
    }

    [Fact]
    public async Task Ten_Letters_Are_Quoted_And_Laid_Out_Within_A_Minute()
    {
        Session.DraftSign(ShopFloor.Sign("mica-sang-formex", ("ĂN", 200)), Retail);
        var spec = ShopFloor.Sign("mica-sang-formex", ("TIỆM VÀNG", 300), ("Mỹ", 300));
        Assert.Equal(10, spec.Lines.Sum(line => line.Text.Count(char.IsLetter)));

        var clock = Stopwatch.StartNew();
        var first = Session.DraftSign(spec, Retail);
        var drafting = clock.Elapsed;
        Session.SavePrices(Session.Prices with { OverheadPercent = Session.Prices.OverheadPercent + 5 });
        clock.Restart();
        var again = Session.DraftSign(spec with { Quantity = 2 }, Retail);
        var pricing = clock.Elapsed;
        clock.Restart();
        var layout = await Session.LayOutAsync([spec], null, Retail, new LayoutOptions(), null, default);
        var nesting = clock.Elapsed;

        OrderChecks.HoldsEveryPiece(layout);
        Assert.InRange(drafting.TotalSeconds, 0, 1);
        Assert.InRange(pricing.TotalSeconds, 0, 0.3);
        Assert.InRange(nesting.TotalSeconds, 0, 60);
        Assert.Same(first.Build.Parts, again.Build.Parts);
        Assert.True(again.Estimate.Cost.TotalVnd > first.Estimate.Cost.TotalVnd);
    }

    [Fact]
    public void Changed_Sheet_Or_Module_Is_Built_Anew()
    {
        var spec = ShopFloor.Sign("mica-sang-nhom", ("L", 300));
        var before = Session.DraftSign(spec, Retail).Build;
        var prices = Session.Prices;
        Session.SavePrices(prices with
        {
            LedModules = [.. prices.LedModules.Select(module => module with { LengthMm = module.LengthMm + 20 })],
        });
        var after = Session.DraftSign(spec, Retail).Build;
        Assert.True(after.Leds!.PitchMm > before.Leds!.PitchMm);
    }

    [Fact]
    public async Task Signs_Share_Sheets_And_Their_Price_To_The_Dong()
    {
        var layout = await LayOut(ShopFloor.Sign("mica-sang-formex", ("AN", 300)),
            ShopFloor.Sign("mica-sang-formex", ("Ơ", 250)) with { Quantity = 3 },
            ShopFloor.Sign("mica-formex", ("K", 200)));
        OrderChecks.HoldsEveryPiece(layout);
        var faces = layout.Plans.Single(plan => plan.MaterialId == "mica-sua-3");
        var onOneSheet = faces.Sheets[0].Parts.Select(part => part.Part.Id[0]).Distinct().Order();
        Assert.Equal(['A', 'B'], onOneSheet);

        var paid = layout.Signs.Sum(sign => sign.Estimate.Cost.Lines
            .Where(line => line.Group == CostGroup.Sheet).Sum(line => line.AmountVnd));
        Assert.Equal(layout.Plans.Sum(plan => plan.Sheets.Sum(sheet => sheet.Stock.PriceVnd)), paid);
        var kept = layout.Signs.Sum(sign => sign.Estimate.Cost.Lines
            .Where(line => line.Group == CostGroup.Offcut).Sum(line => line.AmountVnd));
        Assert.Equal(-layout.Offcuts.Sum(piece => piece.ValueVnd), kept);
        Assert.Equal(3, Session.QuoteFor(layout, [], []).Lines.Count);
    }

    [Fact]
    public async Task Saved_Order_Opens_With_The_Same_Sheets_And_Costs()
    {
        var laser = new LaserJob { Items = [Plate("thep-2", 4)], SheetCharge = SheetCharge.WholeSheets };
        var spec = ShopFloor.Sign("mica-formex", ("A", 200));
        var layout = await LayOut([spec, spec with { Quantity = 2 }], laser);
        var saved = Session.Orders.Save(Save(layout) with { Laser = laser, CutPlans = layout.Plans });
        var opened = Session.LayoutOf(Session.Orders.Load(saved.Number));
        // Shapes are saved to 0.0001 mm, which may move a rounded amount by a dong or two.
        foreach (var (before, after) in layout.Signs.Zip(opened.Signs))
            Assert.InRange(after.Estimate.Cost.TotalVnd - before.Estimate.Cost.TotalVnd, -3, 3);
        Assert.Equal(layout.Laser!.Lines.Select(line => line.AmountVnd),
            opened.Laser!.Lines.Select(line => line.AmountVnd));
        Assert.Equal(layout.Offcuts.Count, opened.Offcuts.Count);
    }

    [Fact]
    public async Task Sheets_The_Customer_Brings_Are_Not_Mixed_With_The_Shops()
    {
        var laser = new LaserJob
        {
            Items = [Plate("mica-mau-2", 2)],
            SheetCharge = SheetCharge.CustomerSupplied,
        };
        var layout = await LayOut([ShopFloor.Sign("mica-formex", ("A", 200))], laser);
        var acrylic = layout.Plans.Single(plan => plan.MaterialId == "mica-mau-2");
        Assert.Equal([1, 2], acrylic.Sheets.Select(sheet => sheet.Number));
        Assert.DoesNotContain(layout.Offcuts, piece => piece is { MaterialId: "mica-mau-2", SheetNumber: 2 });
        var sign = Assert.Single(layout.Signs).Estimate.Cost.Lines.Where(line => line.Name.Contains("Mica màu"));
        Assert.Equal(1, sign.First(line => line.Group == CostGroup.Sheet).Quantity);
    }

    [Fact]
    public async Task Next_Order_Uses_The_Leftovers_Of_The_Last()
    {
        var spec = ShopFloor.Sign("cat-phang", ("N", 200));
        var first = await LayOut(spec);
        Session.MarkCut(Save(first), first, first.Offcuts);
        var second = await LayOut(spec);
        var sheet = Assert.Single(Assert.Single(second.Plans).Sheets);
        Assert.NotNull(sheet.Stock.OffcutId);
        var without = await Session.LayOutAsync([spec], null, Retail, ShopFloor.Quick with { UseOffcuts = false }, null,
            default);
        Assert.Null(Assert.Single(Assert.Single(without.Plans).Sheets).Stock.OffcutId);
    }

    [Fact]
    public async Task Each_Color_Gets_Sheets_Files_Cost_And_Leftovers_Of_Its_Own()
    {
        var red = ShopFloor.Sign("cat-phang", ("MO", 200)) with { FaceColor = "Đỏ" };
        var blue = ShopFloor.Sign("cat-phang", ("AN", 200)) with { FaceColor = "xanh dương" };
        var core = ShopFloor.Sign("mica-formex", ("I", 200)) with { FaceColor = "đỏ" };
        var layout = await LayOut(red, blue, core);
        OrderChecks.HoldsEveryPiece(layout);
        var faces = layout.Plans.Where(plan => plan.MaterialId == "mica-mau-2").ToList();
        Assert.Equal(["xanh dương", "đỏ"], faces.Select(plan => plan.Color).Order(StringComparer.Ordinal));
        foreach (var (color, signs) in new[] { ("đỏ", "AC"), ("xanh dương", "B") })
        {
            var plan = faces.Single(plan => plan.Color == color);
            Assert.Equal(1, plan.Sheets[0].Number);
            Assert.Equal(signs, string.Concat(plan.Sheets.SelectMany(sheet => sheet.Parts)
                .Select(part => part.Part.Id[0]).Distinct().Order()));
            Assert.Contains($"Mica {color} 2 mm", plan.Sheets[0].Stock.Name);
        }
        var files = OrderChecks.ExportsRight(Session, layout);
        Assert.Equal(3, files.Select(choice => choice.Settings.FileCode).Distinct().Count());
        var paid = layout.Signs.Sum(sign => sign.Estimate.Cost.Lines
            .Where(line => line.Group == CostGroup.Sheet).Sum(line => line.AmountVnd));
        Assert.Equal(layout.Plans.Sum(plan => plan.Sheets.Sum(sheet => sheet.Stock.PriceVnd)), paid);

        Session.MarkCut(Save(layout), layout, layout.Offcuts);
        var again = Assert.Single((await LayOut(blue)).Plans);
        var used = Session.Offcuts.Load().Value.Items.Single(item => item.Id == again.Sheets[0].Stock.OffcutId);
        Assert.Equal("xanh dương", used.Color);
        var green = Assert.Single((await LayOut(blue with { FaceColor = "xanh lá" })).Plans);
        Assert.Null(green.Sheets[0].Stock.OffcutId);
    }

    [Fact]
    public async Task Order_Stays_Uncut_When_The_Shelf_Refuses()
    {
        var spec = ShopFloor.Sign("cat-phang", ("N", 200));
        var first = await LayOut(spec);
        Session.MarkCut(Save(first), first, first.Offcuts);
        var second = await LayOut(spec);
        var order = Save(second);
        var offcut = second.Plans[0].Sheets[0].Stock.OffcutId!;
        Session.Offcuts.Reserve(offcut, "BG-2701-999");
        var refused = Assert.Throws<ShopDataException>(() => Session.MarkCut(order, second, []));
        Assert.Contains("BG-2701-999", refused.Message);
        Assert.Equal(OrderStatus.Quoted, Session.Orders.Load(order.Number).Status);

        // The order on screen is still the newest one, so it can be laid out again and saved.
        Assert.Equal("Xếp lại", Session.SaveOrder(order with { Notes = "Xếp lại", CutPlans = [] }).Notes);
    }

    /// <summary>The leftover goes to the order saved first; the other one is told before anything is written.</summary>
    [Fact]
    public async Task A_Leftover_Is_Promised_To_One_Order_Only()
    {
        var spec = ShopFloor.Sign("cat-phang", ("N", 200));
        var first = await LayOut(spec);
        Session.MarkCut(Save(first), first, first.Offcuts);
        var (ours, theirs) = (await LayOut(spec), await LayOut(spec));
        var piece = ours.Plans[0].Sheets[0].Stock.OffcutId!;
        Assert.Equal(piece, theirs.Plans[0].Sheets[0].Stock.OffcutId);

        var saved = Session.SaveOrder(Unsaved(ours));
        Assert.Equal(saved.Number, HolderOf(piece));
        var refused = Assert.Throws<ShopDataException>(() => Session.SaveOrder(Unsaved(theirs)));
        Assert.Contains(saved.Number, refused.Message);
        Assert.Equal(2, Session.Orders.List().Orders.Count);
        Assert.NotEqual(piece, (await LayOut(spec)).Plans[0].Sheets[0].Stock.OffcutId);

        // Laid out again without it, the order lets the piece go.
        saved = Session.SaveOrder(saved with { CutPlans = [] });
        Assert.Null(HolderOf(piece));
        Session.SaveOrder(Unsaved(theirs));

        // The first order, cancelled meanwhile, comes back without the sheet it no longer has.
        var lost = Session.TakeUpAgain(saved with { CutPlans = ours.Plans });
        Assert.Empty(lost.CutPlans);
        Assert.NotEqual(saved.Number, HolderOf(piece));
    }

    private string? HolderOf(string id) => Session.Offcuts.Load().Value.Items.Single(item => item.Id == id).ReservedBy;

    private Order Unsaved(JobLayout layout) => new()
    {
        Id = "",
        Number = "",
        Signs = layout.Signs.Select(sign => sign.Spec).ToList(),
        Quote = Session.QuoteFor(layout, [], []),
        CutPlans = layout.Plans,
    };

    /// <summary>
    /// A machine hour is only spent once: a whole sheet laid out for a cutting job may not show a loss while the
    /// cutting itself earns its price.
    /// </summary>
    [Fact]
    public async Task Whole_Sheets_Earn_Their_Markup()
    {
        var laser = new LaserJob { Items = [Plate("thep-3", 150)], SheetCharge = SheetCharge.WholeSheets };
        var layout = await LayOut([], laser);
        var quote = Session.QuoteFor(layout, [], []);
        var sheets = quote.Lines.Where(line => line.Unit == "tấm").ToList();
        Assert.NotEmpty(sheets);
        Assert.All(sheets, line => Assert.Equal(1.1, (double)line.AmountVnd / line.CostVnd, 3));
        Assert.InRange(quote.Margin, 0.1, 0.45);
    }

    [Fact]
    public async Task Quote_Keeps_The_Price_Chosen_And_Takes_The_New_Cost()
    {
        var spec = ShopFloor.Sign("mica-sang-formex", ("AN", 300));
        var draft = Session.DraftSign(spec, Retail);
        var typed = draft.Estimate.Prices[0] with { UnitVnd = 1_234_000 };
        var before = Session.QuoteFor(new JobLayout { Signs = [draft] }, [typed], []);
        Assert.Equal(1_234_000, Assert.Single(before.Lines).AmountVnd);
        var layout = await LayOut(spec);
        var line = Assert.Single(Session.QuoteFor(layout, [typed], []).Lines);
        Assert.Equal(1_234_000, line.AmountVnd);
        Assert.Equal(layout.Signs[0].Estimate.Cost.TotalVnd, line.CostVnd);
    }

    [Fact]
    public async Task Long_Sides_And_A_Panel_As_Wide_As_The_Sheet_Are_Laid_Out()
    {
        // The sides of this N are longer than a sheet, and were once cut too long for a router's margin.
        var letter = ShopFloor.Sign("mica-sang-formex", ("N", 600));
        var spec = letter with { Panel = new PanelSpec(3000, 900, "alu-3") };
        var layout = await LayOut(spec);
        OrderChecks.HoldsEveryPiece(layout);
        OrderChecks.ExportsRight(Session, layout);
        Assert.Contains(layout.Notices, notice => notice.Text.StartsWith("Tấm nền lấy hết khổ tấm"));
    }

    [Fact]
    public async Task Panel_With_Many_Letters_Cut_Out_Keeps_To_The_Time()
    {
        var clock = Stopwatch.StartNew();
        var layout = await LayOut(ShopFloor.Sign("alu-khoet", ("NHÀ THUỐC ĐỨC TÍN", 200)));
        OrderChecks.HoldsEveryPiece(layout);
        Assert.InRange(clock.Elapsed.TotalSeconds, 0, 20);
    }

    [Fact]
    public void Suggested_Price_Is_The_Middle_Of_The_Good_Ones()
    {
        var draft = Session.DraftSign(ShopFloor.Sign("mica-sang-formex", ("NHÀ THUỐC", 600)), Retail);
        var list = draft.Estimate.Prices.Where(price => price.Method != PriceMethod.CostPlusMargin).ToList();
        Assert.Equal(3, list.Count);
        var middle = list.Select(price => price.UnitVnd).Order().ElementAt(1);
        Assert.Equal(middle, ShopSession.SuggestPrice(draft)!.UnitVnd);
    }

    [Fact]
    public void Cut_Out_Panel_Is_Priced_By_The_Panel()
    {
        var draft = Session.DraftSign(ShopFloor.Sign("alu-khoet", ("AN", 300)), Retail);
        var panel = draft.Build.Parts.Single(part => part.Name == "Tấm nền").Shape;
        var rate = Session.Prices.RetailSigns.Single(list => list.ConstructionId == "alu-khoet").PerSquareMeterVnd;
        var price = draft.Estimate.Prices.Single(price => price.Method == PriceMethod.SquareMeter);
        Assert.InRange(price.UnitVnd - panel.Width * panel.Height / 1e6 * rate, -1000, 1000);
    }

    [Fact]
    public async Task Machine_Chosen_Once_Is_Offered_Again_For_Any_Thickness()
    {
        var layout = await LayOut(ShopFloor.Sign("mica-sang-formex", ("N", 200)));
        var usual = Session.DefaultMachines(layout);
        Assert.Equal(["dxf-laser-mica", "dxf-r12"],
            usual.OrderBy(choice => choice.MaterialId == "formex-5").Select(choice => choice.FormatId));
        var router = Session.StartingRouter("formex-5", RouterZero.TableTop) with { FeedMmPerMinute = 999 };
        var chosen = usual.Select(choice => choice.MaterialId == "formex-5"
            ? choice with { FormatId = "gcode-richauto", Settings = choice.Settings with { Router = router } }
            : choice).ToList();
        Assert.True(Session.ExportCutting(layout, chosen, floor.CutFolder, false).Succeeded);

        var thicker = await LayOut(ShopFloor.Sign("mica-formex", ("N", 200)));
        var remembered = Session.DefaultMachines(thicker).Single(choice => choice.MaterialId == "formex-10");
        Assert.Equal("gcode-richauto", remembered.FormatId);
        Assert.Equal(999, remembered.Settings.Router!.FeedMmPerMinute);
        Assert.Equal(10, remembered.Settings.Router.ThicknessMm);
    }

    [Fact]
    public async Task Export_Asks_Before_Replacing_And_Writes_Nothing_Until_Then()
    {
        var layout = await LayOut(ShopFloor.Sign("mica-formex", ("N", 200)));
        var machines = Session.DefaultMachines(layout);
        var written = Session.ExportCutting(layout, machines, floor.CutFolder, false).Files;
        File.Delete(written[0].Path);
        var refused = Session.ExportCutting(layout, machines, floor.CutFolder, false);
        Assert.False(refused.Succeeded);
        Assert.Equal(Path.GetFileName(written[1].Path), Assert.Single(refused.ExistingFiles));
        Assert.False(File.Exists(written[0].Path));
        Assert.True(Session.ExportCutting(layout, machines, floor.CutFolder, true).Succeeded);
    }

    [Fact]
    public void Drawing_Becomes_A_Sign_Of_The_Height_Asked()
    {
        var logo = Region.Circle(500, 500, 100).Subtract(Region.Circle(500, 500, 40));
        var spec = ShopFloor.Sign("mica-sang-formex") with { Artwork = new ArtworkFile("logo.dxf", [logo.Paths], 400) };
        var draft = Session.DraftSign(spec, Retail);
        var shape = Assert.Single(draft.Build.Artwork.Glyphs).Shape;
        Assert.Equal((0.0, 0.0), (Math.Round(shape.MinX, 1), Math.Round(shape.MinY, 1)));
        Assert.Equal(400, shape.Height, 1);
        Assert.Contains(draft.Build.Parts, part => part.Name.StartsWith("Mặt hình 1"));
        OrderChecks.IsLitAndPriced(draft);
    }

    [Fact]
    public void Empty_And_Broken_Requests_Say_What_To_Do()
    {
        var empty = Session.DraftSign(ShopFloor.Sign("mica-sang-formex", (" ", 300)), Retail);
        Assert.Contains("Gõ chữ", Assert.Single(empty.Notices).Text);
        Assert.Empty(empty.Estimate.Prices);
        var spec = ShopFloor.Sign("mica-sang-formex", ("AN", 300));
        var lost = spec with { Lines = [spec.Lines[0] with { Font = new FontChoice("Mất", "", "khong-co.ttf") }] };
        Assert.Contains("font", Assert.Single(Session.DraftSign(lost, Retail).Notices).Text);
    }

    [Fact]
    public async Task Layout_Stops_When_Cancelled()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        var spec = ShopFloor.Sign("mica-sang-formex", ("TIỆM VÀNG KIM BẢO", 300));
        var clock = Stopwatch.StartNew();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Session.LayOutAsync([spec], null, Retail, new LayoutOptions(), null, stop.Token));
        Assert.InRange(clock.Elapsed.TotalSeconds, 0, 6);
    }

    private static LaserItem Plate(string material, int count) => new()
    {
        Name = "Mặt bích",
        Shape = Region.Circle(60, 60, 60).Subtract(Region.Circle(60, 60, 20)),
        MaterialId = material,
        Quantity = count,
    };
}
