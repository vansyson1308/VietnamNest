using System.Diagnostics;
using OpenNest.Product;
using OpenNest.Product.Pages;
using OpenNest.Product.Pages.Signs.Dialogs;
using OpenNest.Product.Pages.Signs.Model;
using OpenNest.Product.Pages.Signs.Widgets;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Signs;
using Xunit.Abstractions;

namespace VietnamNest.Shop.UiTests.Signs;

/// <summary>The sign page in its window: what a shop does, how many clicks it takes and how it looks.</summary>
public sealed class SignPageTests(ITestOutputHelper output)
{
    /// <summary>D1: from opening the app to the quote of a ten letter sign in at most eight actions.</summary>
    [Fact]
    public void Ten_Letter_Sign_Becomes_A_Quote_In_Eight_Actions() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        using var stage = new Stage(new ShopShell(shop.Session), Stage.SmallScreen);
        var shell = (ShopShell)stage.Content;
        shell.GoTo(PageId.Home);
        var actions = 0;
        string? printed = null;
        var start = Launcher.Start;
        Launcher.Start = path => printed = path;

        Do("open the sign page", () => shell.StartNew(PageId.Sign));
        var page = (SignPage)shell.CurrentPage!;
        WindowThread.WaitUntil(() => page.FontsReady.IsCompleted);
        Do("type the name", () => page.Inputs.Lines[0].TextBox.Text = "NHÀ HÀNG SEN");
        Do("type the height", () => page.Inputs.Lines[0].HeightBox.Input.Text = "400");
        Do("pick the kind", () => page.Inputs.Kinds.Pick(1));
        var typed = Stopwatch.StartNew();
        WindowThread.WaitUntil(() => !page.Desk.IsWorking);
        Assert.True(typed.Elapsed < TimeSpan.FromSeconds(5), $"Priced after {typed.Elapsed}.");
        Do("pick a price", () => page.Prices.Options.Pick(1));

        Assert.Equal("Xếp tấm", page.Prices.StepButton.Text);
        var nested = Stopwatch.StartNew();
        Do("lay out", page.Prices.StepButton.PerformClick);
        WindowThread.WaitUntil(() => page.LayingOut.IsCompleted, 90);
        Assert.True(nested.Elapsed < TimeSpan.FromSeconds(60), $"Laid out after {nested.Elapsed}.");
        stage.Shoot("sign-d1-laid-out");

        Assert.Equal("Lưu và in báo giá", page.Prices.StepButton.Text);
        Do("save and print", page.Prices.StepButton.PerformClick);
        WindowThread.WaitUntil(() => !page.IsLoading);
        Launcher.Start = start;
        Assert.True(actions <= 8, $"{actions} actions");
        Assert.True(File.Exists(printed));
        Assert.Equal("%PDF", File.ReadAllText(printed!)[..4]);
        Assert.Equal("Xuất file cắt", page.Prices.StepButton.Text);
        output.WriteLine($"{actions} actions, priced in {typed.ElapsedMilliseconds} ms, "
            + $"laid out in {nested.ElapsedMilliseconds} ms, total {page.Desk.Quote.TotalVnd}");

        void Do(string name, Action action)
        {
            actions++;
            output.WriteLine($"{actions}. {name}");
            action();
            WindowThread.Settle();
        }
    });

    [Fact]
    public void Every_View_Is_Clean_And_Pictured() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        var (shell, page) = Open(shop);
        using var stage = new Stage(shell, Stage.SmallScreen);
        shell.GoTo(PageId.Sign);
        WindowThread.WaitUntil(() => page().FontsReady.IsCompleted);
        Edit(page(), input => TwoLines(input, shop) with
        {
            Customer = new Customer { Name = "Quán cà phê An", Phone = "0912 345 678" },
            Extras = [new ExtraItem("Lắp đặt", 800_000, 500_000), new ExtraItem("Khung sắt", 1_200_000, 900_000)],
            DiscountPercent = 5,
        });
        Look("front", SignView.Front);
        page().Middle.IsNight = true;
        Look("night", SignView.Front);
        page().Middle.IsNight = false;
        page().Middle.Show(SignView.Front);
        page().Middle.Pick(3);
        Look("letter", null);
        Look("faces", SignView.Faces);
        Look("backs", SignView.Backs);
        Look("sides", SignView.Sides);
        Look("sheets-empty", SignView.Sheets);
        page().Prices.StepButton.PerformClick();
        WindowThread.WaitUntil(() => page().LayingOut.IsCompleted, 90);
        Look("sheets", SignView.Sheets);
        Privacy.HidesCosts = true;
        Look("hidden-cost", SignView.Front);
        Privacy.HidesCosts = false;
        page().Inputs.ShowMore(true);
        Look("more", SignView.Front);
        ScrollDown(page().Inputs);
        Look("more-below", null);

        void Look(string name, SignView? view)
        {
            if (view is { } wanted)
                page().Middle.Show(wanted);
            stage.Resize(Stage.SmallScreen);
            stage.Shoot($"sign-{name}-1366");
            LayoutCheck.AssertClean(shell);
            stage.Resize(Stage.LargeScreen);
            stage.Shoot($"sign-{name}-1920");
            LayoutCheck.AssertClean(shell);
        }
    });

    [Fact]
    public void Every_Kind_Of_Sign_Has_A_Picture() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        var (shell, page) = Open(shop);
        using var stage = new Stage(shell, Stage.LargeScreen);
        shell.GoTo(PageId.Sign);
        WindowThread.WaitUntil(() => page().FontsReady.IsCompleted);
        foreach (var (kind, index) in SignConstructions.Defaults().Select((kind, i) => (kind, i)))
        {
            Edit(page(), input => input.WithLine(0, line => line with { Text = "TIỆM VÀNG KIM", CapHeightMm = 450 }));
            page().Inputs.Kinds.Pick(index);
            WindowThread.WaitUntil(() => !page().Desk.IsWorking);
            Assert.Null(page().Desk.Failure);
            stage.Shoot($"kind-{kind.Id}");
            LayoutCheck.AssertClean(shell);
        }
    });

    [Fact]
    public void Dialogs_Are_Clean_And_Pictured() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        var (shell, page) = Open(shop);
        using var stage = new Stage(shell, Stage.SmallScreen);
        shell.GoTo(PageId.Sign);
        WindowThread.WaitUntil(() => page().FontsReady.IsCompleted);
        Edit(page(), input => TwoLines(input, shop));
        var desk = page().Desk;
        page().Prices.StepButton.PerformClick();
        WindowThread.WaitUntil(() => page().LayingOut.IsCompleted, 90);
        desk.Save();

        Look("cost", () => new CostDialog(desk.Cost!, true));
        Look("extra", () => new ExtraDialog("Thêm khoản", ["Lắp đặt", "Khung sắt"], asksCost: true));
        Look("terms", () => new TermsDialog(desk.Input));
        Look("customer", () => new CustomerDialog(desk.Input.Customer));
        Look("export", () => new ExportDialog(shop.Session, desk.Layout!, desk.Order!.Number, @"E:\CAT",
            offersTicket: false, _ => throw new InvalidOperationException()));
        Look("cut-done", () => new CutDoneDialog(desk.Layout!.Offcuts, shop.Session.Prices));
        Look("router", () => new RouterDialog("Formex 5 mm",
            shop.Session.StartingRouter("formex-5", Cutting.Export.RouterZero.SheetTop), false));
        var drawing = Path.Combine(shop.Session.Folder.Root, "logo.svg");
        File.WriteAllText(drawing, """
            <svg xmlns="http://www.w3.org/2000/svg" width="200mm" height="120mm" viewBox="0 0 200 120">
              <path d="M10 110 L60 10 L110 110 Z M45 90 L75 90 L60 55 Z" fill-rule="evenodd" fill="#c00"/>
              <circle cx="155" cy="65" r="38" fill="#06c"/>
            </svg>
            """);
        Look("artwork", () => new ArtworkDialog(Importing.DrawingImporter.Import(drawing)));

        static void Look(string name, Func<Form> make)
        {
            using var dialog = make();
            dialog.Show();
            Stage.Shoot(dialog, $"dialog-{name}");
            LayoutCheck.AssertClean(dialog);
        }
    });

    [Fact]
    public void Fonts_Are_Listed_With_The_Typed_Text() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        var shelf = new FontShelf(shop.Session.Fonts);
        using var list = new FontList(shelf, shop.BoldFont, "Phở Gia Truyền") { Size = new Size(440, 440) };
        using var stage = new Stage(list, list.Size);
        list.Start();
        WindowThread.WaitUntil(() => shelf.Listed.Count > 0);
        // Samples are drawn in the background; painting asks for them.
        for (var i = 0; i < 20; i++)
        {
            list.Refresh();
            WindowThread.Settle();
        }
        stage.Shoot("fonts");
    });

    [Fact]
    public void Drawing_Takes_The_Place_Of_An_Empty_Sign_Only() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        var (shell, page) = Open(shop);
        using var stage = new Stage(shell, Stage.SmallScreen);
        shell.GoTo(PageId.Sign);
        WindowThread.WaitUntil(() => page().FontsReady.IsCompleted);
        var logo = new ArtworkFile("logo.svg", [Shapes.Region.Circle(200, 200, 200).Paths], 400);
        page().Use(logo);
        Assert.Single(page().Desk.Input.Items);
        WindowThread.WaitUntil(() => !page().Desk.IsWorking);
        stage.Shoot("sign-artwork-1366");
        LayoutCheck.AssertClean(shell);
        Edit(page(), input => input.Add(SignStart.NewItem(new SignPreferences(), shop.BoldFont, shop.Session.Prices))
            .WithLine(0, line => line with { Text = "AN" }));
        page().Use(logo);
        Assert.Equal(3, page().Desk.Input.Items.Count);
    });

    private static (ShopShell Shell, Func<SignPage> Page) Open(TestShop shop)
    {
        var shell = new ShopShell(shop.Session);
        return (shell, () => (SignPage)shell.CurrentPage!);
    }

    private static void Edit(SignPage page, Func<SignInput, SignInput> change)
    {
        page.Desk.Edit(change);
        WindowThread.WaitUntil(() => !page.Desk.IsWorking);
        WindowThread.Settle();
    }

    private static SignInput TwoLines(SignInput input, TestShop shop) => input.WithSpec(spec => spec with
    {
        Construction = SignConstructions.Defaults(shop.Session.Prices)[1],
        Lines =
        [
            spec.Lines[0] with { Text = "CÀ PHÊ AN", CapHeightMm = 500 },
            spec.Lines[0] with { Text = "Trà, bánh & kem", CapHeightMm = 250 },
        ],
    });

    private static void ScrollDown(Panel panel)
    {
        panel.AutoScrollPosition = new Point(0, 10_000);
        WindowThread.Settle();
    }
}
