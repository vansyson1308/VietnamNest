using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using OpenNest.Product;
using OpenNest.Product.Advanced;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages;
using OpenNest.Product.Pages.Signs.Dialogs;
using OpenNest.Product.Pages.Signs.Model;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Workflows;
using Xunit.Abstractions;

namespace VietnamNest.Shop.UiTests;

/// <summary>A day of opening and closing, and hands that type anything anywhere.</summary>
public sealed class EnduranceTests(ITestOutputHelper output)
{
    /// <summary>A few come and go with fonts and themes Windows keeps; a leak grows with every round.</summary>
    private const int Allowed = 25;

    private static readonly string[] Junk =
    [
        "abc", "-5", "1e9", "99999999999999999999", "1,2,3", "  ", "12..5", "NaN", "0", "½", "\t", new('9', 400), "𝟛🙂",
    ];

    /// <summary>In parts, as opening every dialog this often takes minutes.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Dialogs_Give_Their_Handles_Back(int part) => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        foreach (var (name, create) in Dialogs(shop).Where((_, i) => i % 3 == part))
            AssertNoGrowth(name, 60, () => Flash(create()));
    });

    [Fact]
    public void A_Question_Asked_All_Day_Gives_Its_Handles_Back() => WindowThread.Run(() =>
        AssertNoGrowth("câu hỏi", 200, () => Flash(new MessageDialog("Lưu không?", "Lưu", "Ở lại", "Không lưu"))));

    [Fact]
    public void Pages_Give_Their_Handles_Back() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        ShopSamples.Fill(shop.Session);
        AssertNoGrowth("pages", 12, () =>
        {
            using var stage = new Stage(new ShopShell(shop.Session), Stage.SmallScreen);
            var shell = (ShopShell)stage.Content;
            foreach (var page in ShopPages.All)
            {
                shell.GoTo(page.Id);
                WindowThread.WaitUntil(() => !shell.CurrentPage!.IsLoading);
            }
        });
    });

    [Fact]
    public void A_Closed_Window_Is_Let_Go() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        ShopSamples.Fill(shop.Session);
        var left = OpenAndClose(shop);
        WindowThread.WaitUntil(() =>
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            return left.Count(page => page.Reference.IsAlive) == 0 || left[0].Tries++ > 40;
        });
        Assert.Empty(left.Where(page => page.Reference.IsAlive).Select(page => page.Name));
    });

    [Fact]
    public void Every_Dialog_Answers_Enter_And_Esc() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        foreach (var (name, create) in Dialogs(shop))
        {
            using var dialog = create();
            Assert.True(dialog.AcceptButton is not null, $"{name} has no button for Enter.");
            Assert.True(dialog.CancelButton is not null, $"{name} has no button for Esc.");
        }
    });

    [Theory]
    [InlineData(nameof(PageId.Sign))]
    [InlineData(nameof(PageId.Laser))]
    [InlineData(nameof(PageId.Orders))]
    [InlineData(nameof(PageId.Offcuts))]
    [InlineData(nameof(PageId.Prices))]
    [InlineData(nameof(PageId.Shop))]
    public void Page_Takes_Anything_Typed(string page) => WindowThread.Run(() =>
    {
        var id = Enum.Parse<PageId>(page);
        using var shop = new TestShop();
        ShopSamples.Fill(shop.Session);
        var shell = new ShopShell(shop.Session);
        using var stage = new Stage(shell, Stage.SmallScreen);
        shell.GoTo(id);
        WindowThread.WaitUntil(() => !shell.CurrentPage!.IsLoading);
        if (id == PageId.Laser)
            shell.OpenOrder(shop.Session.Orders.Load(OrderWithLaser(shop.Session)));
        if (shell.CurrentPage is SignPage sign)
        {
            WindowThread.WaitUntil(() => sign.FontsReady.IsCompleted);
            sign.Inputs.ShowMore(true);
        }
        WindowThread.Settle();
        var fields = shell.CurrentPage!.All().OfType<InputBox>()
            .Where(field => field is { Visible: true, Enabled: true }).ToList();
        Assert.NotEmpty(fields);
        foreach (var field in fields)
            TypeJunk(field);
        WindowThread.WaitUntil(() => !shell.CurrentPage!.IsLoading);
    });

    [Fact]
    public void Dialogs_Take_Anything_Typed() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        foreach (var (_, create) in Dialogs(shop))
        {
            using var dialog = create();
            dialog.Show();
            foreach (var field in dialog.All().OfType<InputBox>().Where(field => field.Visible).ToList())
                TypeJunk(field);
        }
    });

    private static void TypeJunk(InputBox field)
    {
        var before = field.Input.Text;
        foreach (var text in Junk)
        {
            if (field.IsDisposed)
                return;
            field.Input.Text = text;
            if (field is NumberBox number && text is "abc" or "1e9" or "99999999999999999999" or "NaN" or "½")
                Assert.True(number.Value is null && number.Error is not null, $"{number.AccessibleName} took {text}");
            if (field is NumberBox { Minimum: >= 0 } positive && text == "-5")
                Assert.True(positive.Error is not null, $"{positive.AccessibleName} took -5");
        }
        field.Input.Text = before;
        WindowThread.Settle();
    }

    private static string OrderWithLaser(ShopSession session) =>
        session.Orders.List().Orders.First(order => session.Orders.Load(order.Number).Laser is not null).Number;

    private static List<(string Name, Func<Form> Create)> Dialogs(TestShop shop)
    {
        var session = shop.Session;
        var prices = session.Prices;
        var spec = ShopSamples.SpecOf("AN");
        var draft = session.DraftSign(spec, new Customer());
        var layout = session.LayoutOf(new Order
        {
            Id = "",
            Number = "",
            Signs = [spec],
            CutPlans = [ShopSamples.PlanOnOneSheet()],
        });
        var router = session.StartingRouter(ShopSamples.Acrylic, Cutting.Export.RouterZero.SheetTop);
        return
        [
            ("thêm tấm thừa", () => new AddOffcutDialog(prices, null)),
            ("kệ", () => new ShelfDialog([session.Offcuts.Load().Value.Items.FirstOrDefault()
                ?? session.Offcuts.Add(ShopSamples.Acrylic, Shapes.Region.Rectangle(0, 0, 500, 400), "Kệ 1")])),
            ("vật liệu mới", () => new AddMaterialDialog()),
            ("dưỡng lắp", () => new TemplateDialog([draft.Build])),
            ("câu hỏi", () => new MessageDialog("Lưu không?", "Lưu", "Ở lại", "Không lưu")),
            ("thông báo", () => new MessageDialog("Xong.", "Đã hiểu", null)),
            ("khách", () => new CustomerDialog(new Customer())),
            ("giá vốn", () => new CostDialog(draft.Estimate.Cost, false)),
            ("điều kiện", () => new TermsDialog(new SignInput())),
            ("việc thêm", () => new ExtraDialog("Thêm việc khác", ["Lắp đặt"], asksCost: true)),
            ("dao", () => new RouterDialog("Mica", router, false)),
            ("cắt xong", () => new CutDoneDialog(layout.Offcuts, prices)),
            ("xuất file", () => new ExportDialog(session, layout, "BG-2701-001", @"C:\cat", true,
                _ => throw new InvalidOperationException())),
            ("giới thiệu", () => new AboutDialog(@"C:\du-lieu")),
            ("giấy phép", () => new NoticesDialog()),
            ("khoá", () => new LicenseKeyDialog()),
            ("lỗi", () => new ErrorDialog(new InvalidOperationException("thử"), null, false)),
            ("xuất xếp tay", () => new MachineExportDialog(MachineExportTests.NestWithOnePart(), 0, new())),
        ];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<Kept> OpenAndClose(TestShop shop)
    {
        using var stage = new Stage(new ShopShell(shop.Session), Stage.SmallScreen);
        var shell = (ShopShell)stage.Content;
        var pages = new List<Kept> { new("shell", new WeakReference(shell)) };
        foreach (var page in ShopPages.All)
        {
            shell.GoTo(page.Id);
            WindowThread.WaitUntil(() => !shell.CurrentPage!.IsLoading);
            pages.Add(new Kept(page.Title, new WeakReference(shell.CurrentPage)));
        }
        if (shell.All().OfType<SignPage>().FirstOrDefault() is { } sign)
            WindowThread.WaitUntil(() => sign.FontsReady.IsCompleted);
        WindowThread.Settle();
        return pages;
    }

    private sealed record Kept(string Name, WeakReference Reference)
    {
        public int Tries { get; set; }
    }

    private static void Flash(Form dialog)
    {
        using (dialog)
        {
            dialog.Show();
            Application.DoEvents();
        }
    }

    private void AssertNoGrowth(string name, int rounds, Action round)
    {
        for (var i = 0; i < 3; i++)
            round();
        var before = Handles();
        for (var i = 0; i < rounds; i++)
            round();
        WindowThread.Settle();
        var after = Handles();
        output.WriteLine($"{name}: GDI {before.Gdi} -> {after.Gdi}, USER {before.User} -> {after.User}");
        Assert.True(after.Gdi - before.Gdi <= Allowed && after.User - before.User <= Allowed,
            $"{name}: GDI {before.Gdi} -> {after.Gdi}, USER {before.User} -> {after.User} in {rounds} rounds");
    }

    private static (int Gdi, int User) Handles()
    {
        for (var i = 0; i < 2; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        var process = GetCurrentProcess();
        return (GetGuiResources(process, 0), GetGuiResources(process, 1));
    }

    [DllImport("user32.dll")]
    private static extern int GetGuiResources(nint process, int kind);

    [DllImport("kernel32.dll")]
    private static extern nint GetCurrentProcess();
}
