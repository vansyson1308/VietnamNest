using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Importing;
using VietnamNest.Shop.LaserQuotes;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Storage;
using VietnamNest.Shop.Tests.Storage;
using VietnamNest.Shop.Workflows;

namespace VietnamNest.Shop.Tests.LaserQuotes;

public class LaserDeskTests
{
    private static readonly PriceBook Prices = SamplePrices.Create();

    [Fact]
    public void A_New_Page_Asks_For_Files()
    {
        var desk = new LaserDesk(Prices);

        Assert.Equal(LaserStep.AddFiles, desk.View.Next);
        Assert.False(desk.View.CanSave);
        Assert.False(desk.View.IsChanged);
        Assert.Equal(0, desk.View.Quote.TotalVnd);
    }

    [Fact]
    public void Fill_Takes_Material_And_Quantity_From_The_Name_As_A_Guess()
    {
        var desk = Filled("mat bich inox304 3mm x10.dxf");

        var row = Assert.Single(desk.View.Rows);
        Assert.Equal("inox-304-2b-3", row.Row!.MaterialId);
        Assert.Equal(10, row.Row.Quantity);
        Assert.Equal(RowState.Guessed, row.State);
        Assert.Equal(LaserStep.ConfirmGuesses, desk.View.Next);
        Assert.False(desk.View.CanSave);

        desk.ConfirmGuesses();

        Assert.Equal(RowState.Ready, desk.View.Rows[0].State);
        Assert.Equal(LaserStep.LayOut, desk.View.Next);
        Assert.True(desk.View.CanSave);
    }

    [Fact]
    public void View_Adds_Up_Whole_Quantities()
    {
        var desk = Filled("tam thep 3mm x10.dxf");

        var row = desk.View.Rows[0];

        // 100 x 50 with a 10 x 10 hole: 300 + 40 mm of cut, two pierces, 4900 mm² of 3 mm steel.
        Assert.Equal(3.4, row.CutMeters, 6);
        Assert.Equal(20, row.Pierces);
        Assert.Equal(4900 * 3 * 7.85 / 1e6 * 10, row.WeightKg, 6);
        Assert.Equal(desk.View.Estimate.Items[0].CuttingVnd * 10, row.CuttingVnd);
        Assert.True(row.CuttingVnd > 0);
    }

    [Fact]
    public void Prices_Stay_With_Their_Rows_When_Materials_Alternate()
    {
        var desk = Filled("a thep 3mm.dxf", "b mica trong 3mm.dxf", "c thep 3mm x2.dxf");

        var amounts = desk.View.Rows.Select(row => row.CuttingVnd).ToList();

        Assert.Equal(amounts[0] * 2, amounts[2]);
        Assert.NotEqual(amounts[0], amounts[1]);
    }

    [Fact]
    public void Rows_Without_Material_Are_Blocked_Until_It_Is_Chosen()
    {
        var desk = Filled("a 3mm.dxf", "b 5mm.dxf");
        Assert.Equal(LaserStep.ChooseMaterials, desk.View.Next);
        Assert.All(desk.View.Rows, row => Assert.Equal(RowState.Blocked, row.State));

        desk.SetKind(AllRows(desk), "Thép SS400");

        Assert.Equal(["thep-3", "thep-5"], desk.Draft.Rows.Select(row => row.MaterialId));
        Assert.Equal(LaserStep.LayOut, desk.View.Next);
    }

    [Fact]
    public void Changing_The_Kind_Never_Picks_Another_Thickness()
    {
        var desk = Filled("a thep 12mm.dxf");

        desk.SetKind(AllRows(desk), "Mica trong");

        Assert.Null(desk.Draft.Rows.Single().MaterialId);
        Assert.Contains("12 mm", desk.View.Rows[0].Problem);
    }

    [Fact]
    public void One_Bad_File_Gets_A_Red_Row_And_The_Rest_Is_Priced()
    {
        var desk = new LaserDesk(Prices);
        desk.AddFiles(["/x/a thep 3mm.dxf", "/x/hong.dxf"]);
        desk.Fill([Read(desk.Draft.Files[0]), Broken(desk.Draft.Files[1])]);
        desk.ConfirmGuesses();

        Assert.Equal(RowState.Unreadable, desk.View.Rows[1].State);
        Assert.Equal("File hỏng.", desk.View.Rows[1].Problem);
        Assert.True(desk.View.CanSave);
        Assert.Single(desk.Draft.ToJob().Items);
    }

    [Fact]
    public void A_Part_Larger_Than_Every_Sheet_Is_Blocked()
    {
        var desk = new LaserDesk(Prices);
        desk.AddFiles(["/x/a thep 3mm.dxf"]);
        desk.Fill([Read(desk.Draft.Files[0], Region.Rectangle(0, 0, 7000, 100))]);

        Assert.Equal(RowState.Blocked, desk.View.Rows[0].State);
        Assert.Contains("7000 × 100", desk.View.Rows[0].Problem);
    }

    [Fact]
    public void A_Hole_Narrower_Than_The_Sheet_Is_Pointed_Out()
    {
        var desk = Filled("a thep 12mm.dxf");

        Assert.Equal(RowState.Doubtful, desk.View.Rows[0].State);
        Assert.Contains("10 mm", desk.View.Rows[0].Problem);
    }

    [Fact]
    public void Adding_The_Same_File_Twice_Adds_It_Once()
    {
        var desk = new LaserDesk(Prices);

        Assert.Equal(2, desk.AddFiles(["/x/a.dxf", "/x/b.dxf"]));
        Assert.Equal(0, desk.AddFiles(["/x/A.dxf", "/x/b.dxf"]));
        Assert.Equal(2, desk.Draft.Files.Count);
    }

    [Fact]
    public void Undo_Brings_Removed_Rows_Back()
    {
        var desk = Filled("a thep 3mm.dxf", "b thep 3mm.dxf");
        var before = desk.Draft.Files;
        desk.Remove([desk.Draft.Files[0].Rows[0].Id]);
        Assert.Single(desk.Draft.Files);

        desk.Undo();

        Assert.Equal(before, desk.Draft.Files);
    }

    [Fact]
    public void Undo_Keeps_Files_Read_Since()
    {
        var desk = new LaserDesk(Prices);
        desk.AddFiles(["/x/a thep 3mm.dxf"]);
        desk.AddFiles(["/x/b thep 3mm.dxf"]);
        desk.Fill([.. desk.Draft.Files.Select(file => Read(file))]);

        desk.Undo();

        Assert.False(Assert.Single(desk.Draft.Files).IsReading);
    }

    [Fact]
    public void A_Layout_Falls_Away_When_A_Quantity_Changes_And_Stays_When_The_Customer_Does()
    {
        var desk = LaidOut("a thep 3mm x4.dxf");
        Assert.Equal(LaserStep.SaveQuote, desk.View.Next);

        desk.Edit(draft => draft with { Customer = new Customer { Name = "Acme" }, Rush = true });
        Assert.NotNull(desk.Layout);

        desk.SetQuantity(AllRows(desk), 5);
        Assert.Null(desk.Layout);
        Assert.Equal(LaserStep.LayOut, desk.View.Next);
    }

    [Fact]
    public void A_Layout_For_Rows_That_Changed_Meanwhile_Is_Refused()
    {
        var desk = Filled("a thep 3mm x4.dxf");
        var items = desk.Draft.ToJob().Items;
        desk.SetQuantity(AllRows(desk), 5);

        Assert.False(desk.UseLayout(PlanFor(items), items));
        Assert.Null(desk.Layout);
    }

    [Fact]
    public void Sheets_Are_Charged_Whole_Once_They_Are_Laid_Out()
    {
        var desk = LaidOut("a thep 3mm x4.dxf");

        // 1250 x 2500 x 3 mm of steel at 15,000 per kg, plus 10 percent.
        var sheet = 1250 * 2500 * 3 * 7.85 / 1e6 * 15_000 * 1.1;
        Assert.Contains(desk.View.Quote.Lines, line => line.Unit == "tấm" && Math.Abs(line.AmountVnd - sheet) < 2);
    }

    [Fact]
    public void A_Typed_Discount_Replaces_The_Price_Books_Tier()
    {
        var desk = LaidOut("a thep 3mm x4.dxf");
        var tier = desk.View.Quote.DiscountPercent;

        desk.Edit(draft => draft with { DiscountPercent = 3 });
        Assert.Equal(3, desk.View.Quote.DiscountPercent);

        desk.Edit(draft => draft with { DiscountPercent = null });
        Assert.Equal(tier, desk.View.Quote.DiscountPercent);
    }

    [Fact]
    public void Steps_Follow_The_Order_From_Save_To_Cut()
    {
        using var folder = new TestFolder();
        var store = new OrderStore(folder.Shop);
        var desk = LaidOut("a thep 3mm x4.dxf");

        desk.Saved(store.Create(desk.ToOrder()));
        Assert.Equal(LaserStep.ExportCutting, desk.View.Next);
        Assert.False(desk.View.IsChanged);

        desk.Saved(store.Save(desk.ToOrder() with { Status = OrderStatus.InProduction }));
        Assert.Equal(LaserStep.MarkCut, desk.View.Next);

        desk.Saved(store.Save(desk.ToOrder() with { Status = OrderStatus.Cut }));
        Assert.Equal(LaserStep.StartNew, desk.View.Next);
        desk.Remove(AllRows(desk));
        Assert.Single(desk.Draft.Files);
    }

    [Fact]
    public void Changing_The_Parts_After_Export_Asks_For_New_Files()
    {
        using var folder = new TestFolder();
        var store = new OrderStore(folder.Shop);
        var desk = LaidOut("a thep 3mm x4.dxf");
        desk.Saved(store.Create(desk.ToOrder() with { Status = OrderStatus.InProduction }));

        desk.SetQuantity(AllRows(desk), 9);
        LayOut(desk);
        desk.Saved(store.Save(desk.ToOrder()));

        Assert.Equal(OrderStatus.Accepted, desk.Order!.Status);
        Assert.Equal(LaserStep.ExportCutting, desk.View.Next);
    }

    [Fact]
    public void An_Order_Opens_As_It_Was_Saved_Even_After_Prices_Went_Up()
    {
        using var folder = new TestFolder();
        var store = new OrderStore(folder.Shop);
        var desk = LaidOut("a thep 3mm x4.dxf", "b mica trong 5mm x2.dxf");
        desk.Edit(draft => draft with
        {
            Customer = new Customer { Name = "Acme", Phone = "0900 000 000" },
            Notes = "Giao chiều",
            DueOn = new DateOnly(2027, 1, 20),
            SheetCharge = SheetCharge.UsedArea,
            Rush = true,
            DiscountPercent = 4,
            Extras = [QuoteBuilder.Extra("Chấn 4 đường", 80_000)],
        });
        var saved = store.Create(desk.ToOrder());

        // Far enough up to pass the minimum job, which hides small changes.
        var dearer = Prices with
        {
            CutRates = [.. Prices.CutRates.Select(rate => rate with { PerMeterVnd = rate.PerMeterVnd * 50 })],
        };
        var again = new LaserDesk(dearer);
        var loaded = store.Load(saved.Number);
        again.Open(loaded, new JobLayout { Plans = loaded.CutPlans });

        Assert.Equal(desk.View.Quote.TotalVnd, again.View.Quote.TotalVnd);
        Assert.True(again.View.ShowsSavedPrices);
        Assert.Equal(desk.Draft.Customer, again.Draft.Customer);
        Assert.Equal(desk.Draft.DueOn, again.Draft.DueOn);
        Assert.Equal(desk.Draft.Notes, again.Draft.Notes);
        Assert.Equal(SheetCharge.UsedArea, again.Draft.SheetCharge);
        Assert.Equal("Chấn 4 đường", again.Draft.Extras.Single().Description);
        Assert.Equal(desk.View.Rows.Select(row => (row.Name, row.Row!.Quantity, row.Row.Kind, row.Row.ThicknessMm)),
            again.View.Rows.Select(row => (row.Name, row.Row!.Quantity, row.Row.Kind, row.Row.ThicknessMm)));
        Assert.Equal(desk.View.CutMeters, again.View.CutMeters, 6);
        Assert.NotNull(again.Layout);
        Assert.Equal(LaserStep.ExportCutting, again.View.Next);

        again.Edit(draft => draft with { Notes = "Giao sáng" });
        Assert.Equal(desk.View.Quote.TotalVnd, again.ToOrder().Quote.TotalVnd);

        again.UseTodaysPrices();
        Assert.True(again.View.Quote.TotalVnd > desk.View.Quote.TotalVnd);
        Assert.True(again.View.IsChanged);
    }

    [Fact]
    public void A_Copy_Starts_A_New_Order_Without_The_Old_Sheets()
    {
        using var folder = new TestFolder();
        var desk = LaidOut("a thep 3mm x4.dxf");
        desk.Saved(new OrderStore(folder.Shop).Create(desk.ToOrder() with { Status = OrderStatus.Cut }));

        desk.CopyAsNew();

        Assert.Null(desk.Order);
        Assert.Null(desk.Layout);
        Assert.False(desk.View.IsLocked);
        Assert.Equal(LaserStep.LayOut, desk.View.Next);
    }

    [Fact]
    public void The_Customers_Own_Sheet_Leaves_Nothing_For_The_Shelf()
    {
        var desk = LaidOut("a thep 3mm x4.dxf");
        Assert.NotEmpty(desk.KeptOffcuts);

        desk.Edit(draft => draft with { SheetCharge = SheetCharge.CustomerSupplied });

        Assert.Empty(desk.KeptOffcuts);
        Assert.NotNull(desk.Layout);
        Assert.DoesNotContain(desk.View.Quote.Lines, line => line.Unit == "tấm");
    }

    [Fact]
    public void Paste_Fills_Rows_Files_And_Tells_What_It_Missed()
    {
        var desk = new LaserDesk(Prices);
        desk.AddFiles(["/x/P01 thep 3mm.dxf", "/x/P02.dxf", "/x/P03.dxf"]);
        var twoPieces = Read(desk.Draft.Files[2]) with
        {
            Items = [Item("P03 (1)", 3), Item("P03 (2)", 1)],
        };
        desk.Fill([Read(desk.Draft.Files[0]), Read(desk.Draft.Files[1]), twoPieces]);

        var result = desk.PasteQuantities("Tên\tSL\nP01\t7\np02.dxf\t8\nP03\t5\nP99\t1");

        Assert.Equal([7, 8, 15, 5], desk.Draft.Rows.Select(row => row.Quantity));
        Assert.Equal(4, result.Filled);
        Assert.Equal(["P99"], result.NotFound);
        Assert.Contains("P99", result.Text);
    }

    [Fact]
    public void Reading_A_File_Again_Keeps_Its_Material_And_Count()
    {
        var desk = Filled("a.dxf");
        desk.SetMaterial(AllRows(desk), "thep-3");
        desk.SetQuantity(AllRows(desk), 6);

        desk.ChangeReading(desk.Draft.Files[0].Id, choices => choices with { Scale = 2 });
        Assert.Equal(RowState.Reading, desk.View.Rows[0].State);
        desk.Fill([Read(desk.Draft.Files[0], Region.Rectangle(0, 0, 200, 100))]);

        var row = desk.Draft.Rows.Single();
        Assert.Equal(("thep-3", 6, 200.0), (row.MaterialId, row.Quantity, row.Shape.Width));
    }

    [Fact]
    public void A_Draft_Comes_Back_After_A_Restart()
    {
        using var folder = new TestFolder();
        var drafts = new LaserDraftStore(folder.Shop);
        var desk = Filled("a thep 3mm x4.dxf");
        desk.ChangeReading(desk.Draft.Files[0].Id, choices => choices with
        {
            Uses = new Dictionary<string, PathUse> { ["KHAC"] = PathUse.Engrave },
        });
        drafts.Save(desk.Draft);

        var draft = new LaserDraftStore(folder.Open()).Load()!;

        Assert.Equal(PathUse.Engrave, draft.Files[0].Choices.Uses["KHAC"]);
        Assert.Equal(4900, draft.Rows.Single().Shape.Area, 3);
        Assert.Equal((4, "thep-3", true), (draft.Rows.Single().Quantity, draft.Rows.Single().MaterialId,
            draft.Rows.Single().MaterialIsGuess));

        drafts.Save(new LaserDraft());
        Assert.Null(drafts.Load());
    }

    [Fact]
    public void Two_Hundred_Files_Are_Shown_Without_A_Pause()
    {
        var desk = new LaserDesk(Prices);
        desk.AddFiles(Enumerable.Range(1, 200).Select(i => $"/x/chi tiet {i} thep 3mm x{i}.dxf"));
        var round = Region.Circle(0, 0, 200);
        desk.Fill([.. desk.Draft.Files.Select(file => Read(file, round.Move(1, 0)))]);
        _ = desk.View;

        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 1; i <= 10; i++)
        {
            desk.SetQuantity([desk.Draft.Files[i].Rows[0].Id], 1000 + i);
            _ = desk.View;
        }

        Assert.True(watch.ElapsedMilliseconds < 1500, $"10 changes took {watch.ElapsedMilliseconds} ms.");
        Assert.Equal(200, desk.View.Rows.Count);
    }

    private static LaserDesk Filled(params string[] names)
    {
        var desk = new LaserDesk(Prices);
        desk.AddFiles(names.Select(name => "/x/" + name));
        desk.Fill([.. desk.Draft.Files.Select(file => Read(file))]);
        return desk;
    }

    private static LaserDesk LaidOut(params string[] names)
    {
        var desk = Filled(names);
        desk.ConfirmGuesses();
        LayOut(desk);
        return desk;
    }

    private static void LayOut(LaserDesk desk)
    {
        var items = desk.Draft.ToJob().Items;
        Assert.True(desk.UseLayout(PlanFor(items), items));
    }

    private static ReadFile Read(LaserFile file, Region? shape = null)
    {
        var item = Item(Path.GetFileNameWithoutExtension(file.Name), 1);
        return new ReadFile(file.Id, new ImportedDrawing { FileName = file.Name },
            [item with { Shape = shape ?? item.Shape }]);
    }

    private static ReadFile Broken(LaserFile file) => new(file.Id, new ImportedDrawing
    {
        FileName = file.Name,
        Failed = true,
        Notices = [new Notice(NoticeLevel.Problem, "File hỏng.")],
    }, []);

    private static LaserItem Item(string name, int quantity) => new()
    {
        Name = name,
        Shape = Region.Rectangle(0, 0, 100, 50).Subtract(Region.Rectangle(20, 20, 10, 10)),
        MaterialId = "",
        Quantity = quantity,
    };

    private static List<string> AllRows(LaserDesk desk) => desk.Draft.Rows.Select(row => row.Id).ToList();

    /// <summary>One sheet per material with the pieces in a row along the bottom.</summary>
    private static JobLayout PlanFor(IReadOnlyList<LaserItem> items)
    {
        var plans = items.GroupBy(item => item.MaterialId).Select(group =>
        {
            var size = Prices.Material(group.Key)!.Sizes[0];
            var stock = new SheetStock
            {
                Id = group.Key,
                Name = "Tấm mới",
                MaterialId = group.Key,
                LengthMm = size.LengthMm,
                WidthMm = size.WidthMm,
                PriceVnd = Prices.Material(group.Key)!.PriceOf(size),
            };
            var parts = group.SelectMany(item => Enumerable.Repeat(item, item.Quantity)).Select((item, i) =>
                new PlacedPart(new CutPart
                {
                    Id = item.Name,
                    Name = item.Name,
                    Shape = item.Shape,
                    MaterialId = item.MaterialId,
                }, 10 + i * 110, 10, 0));
            return new CutPlan(group.Key, [new CutSheet(1, stock, parts.ToList())], []);
        }).ToList();
        return new JobLayout
        {
            Plans = plans,
            Offcuts = plans.SelectMany(plan => OffcutPlanner.Propose(plan, Prices)).ToList(),
        };
    }
}
