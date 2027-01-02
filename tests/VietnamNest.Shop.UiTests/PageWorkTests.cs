using OpenNest.Product;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Orders;

namespace VietnamNest.Shop.UiTests;

/// <summary>Uses the pages as a person would and looks at what was saved.</summary>
public sealed class PageWorkTests
{
    [Fact]
    public void Prices_Typed_In_The_Table_Are_Saved_With_Ctrl_S() => Use(PageId.Prices, hasData: false, (shop, shell) =>
    {
        var grid = shell.CurrentPage!.Find<ShopGrid>();
        var row = grid.Rows.Cast<DataGridViewRow>().First(row => (string)row.Cells[0].Value! == "Mica trắng sữa 3 mm");
        Edit(grid, row.Cells[4], "1.1tr");
        Assert.Equal("1.100.000", row.Cells[4].Value);
        Assert.Equal("1.100.000", row.Cells[6].Value);
        Edit(grid, row.Cells[4], "abc");
        Assert.Equal("1.100.000", row.Cells[4].Value);
        Assert.Equal(892_000, shop.Session.Prices.Material("mica-sua-3")!.Sizes[0].PriceVnd);
        WindowThread.WaitUntil(() => shell.CurrentPage!.Find<AmountRows>().AccessibleName!.Contains("trước là"));
        Stage.Shoot(shell, "prices-changed");

        Assert.True(shell.CurrentPage!.HandleShortcut(Keys.Control | Keys.S));
        Assert.Equal(1_100_000, shop.Session.Prices.Material("mica-sua-3")!.Sizes[0].PriceVnd);
        Assert.True(shop.Session.Prices.IsSample);
    });

    [Fact]
    public void Prices_Tables_All_Fit_A_Small_Screen() => Use(PageId.Prices, hasData: false, (_, shell) =>
    {
        var tabs = shell.CurrentPage!.All().OfType<TabStrip>().First();
        tabs.Focus();
        for (var i = 1; i < 7; i++)
        {
            SendKey(tabs, Keys.Right);
            Assert.Equal(i, tabs.SelectedIndex);
            WindowThread.WaitUntil(() => !shell.CurrentPage!.IsLoading);
            Stage.Shoot(shell, $"prices-tab-{i}");
            LayoutCheck.AssertClean(shell);
        }
    });

    [Fact]
    public void Prices_Become_The_Shops_Own_After_A_Yes() => Use(PageId.Prices, hasData: false, (shop, shell) =>
    {
        Ui.Answer = _ => DialogResult.OK;
        shell.CurrentPage!.Find<ShopButton>("Đây là giá của xưởng em").PerformClick();
        Assert.False(shop.Session.Prices.IsSample);
    });

    [Fact]
    public void Prices_Ask_Before_Leaving_Unsaved_Work() => Use(PageId.Prices, hasData: false, (shop, shell) =>
    {
        var grid = shell.CurrentPage!.Find<ShopGrid>();
        Edit(grid, grid.Rows[0].Cells[4], "999k");
        Ui.Answer = _ => DialogResult.Cancel;
        shell.GoTo(PageId.Home);
        Assert.Equal(PageId.Prices, shell.Current);
        Assert.False(shell.CanClose());
        Ui.Answer = _ => DialogResult.No;
        shell.GoTo(PageId.Home);
        Assert.Equal(PageId.Home, shell.Current);
        Assert.NotEqual(999_000, shop.Session.Prices.Materials[0].Sizes[0].PriceVnd);
    });

    [Fact]
    public void Orders_Are_Removed_And_Brought_Back() => Use(PageId.Orders, hasData: true, (shop, shell) =>
    {
        var page = shell.CurrentPage!;
        var list = page.Find<ShopGrid>();
        Assert.Equal(8, list.Rows.Count);
        var number = (string)list.Rows[0].Cells[0].Value!;
        page.Find<ShopButton>("Xoá").PerformClick();
        WindowThread.WaitUntil(() => list.Rows.Count == 7);
        page.Find<ShopButton>("Đơn đã xoá").PerformClick();
        WindowThread.WaitUntil(() => list.Rows.Count == 1);
        WindowThread.WaitUntil(() => !page.IsLoading);
        Stage.Shoot(shell, "orders-removed");
        page.Find<ShopButton>("Khôi phục đơn").PerformClick();
        WindowThread.WaitUntil(() => list.Rows.Count == 0);
        Assert.Contains(shop.Session.Orders.List().Orders, order => order.Number == number);
    });

    [Fact]
    public void Orders_Are_Found_By_Words_Without_Marks() => Use(PageId.Orders, hasData: true, (_, shell) =>
    {
        var page = shell.CurrentPage!;
        page.Find<TextField>("Tìm đơn").Input.Text = "nha thuoc";
        var list = page.Find<ShopGrid>();
        WindowThread.WaitUntil(() => list.Rows.Count == 1);
        Assert.Equal("Nhà thuốc Đức Tín", list.Rows[0].Cells[1].Value);
    });

    [Fact]
    public void Orders_Print_Through_The_Usual_Program() => Use(PageId.Orders, hasData: true, (_, shell) =>
    {
        var opened = "";
        Launcher.Start = path => opened = path;
        Assert.True(shell.CurrentPage!.HandleShortcut(Keys.Control | Keys.P));
        WindowThread.WaitUntil(() => opened.Length > 0);
        Assert.EndsWith("Báo giá.pdf", opened);
    });

    [Fact]
    public void Offcuts_Used_Leave_The_Shelf() => Use(PageId.Offcuts, hasData: true, (shop, shell) =>
    {
        var page = shell.CurrentPage!;
        var list = page.Find<ShopGrid>();
        Assert.Equal(6, list.Rows.Count);
        var free = list.Rows.Cast<DataGridViewRow>().First(row => (string)row.Cells[7].Value! == "Còn trống");
        free.Selected = true;
        page.Find<ShopButton>("Đã dùng hoặc bỏ").PerformClick();
        WindowThread.WaitUntil(() => list.Rows.Count == 5);
        Assert.Equal(2, shop.Session.Offcuts.Load().Value.Items.Count(item => item.UsedAt is not null));
        Stage.Shoot(shell, "offcuts-toast");
    });

    [Fact]
    public void Shop_Details_And_Tax_Are_Saved_Together() => Use(PageId.Shop, hasData: false, (shop, shell) =>
    {
        var page = shell.CurrentPage!;
        page.Find<TextField>("Tên xưởng").Input.Text = "Biển Hiệu Mẫu";
        page.Find<TextField>("Địa chỉ").Input.Text = "Hà Nội";
        Assert.True(page.Find<ShopButton>("Lưu thông tin").Enabled);
        page.HandleShortcut(Keys.Control | Keys.S);
        var saved = shop.Session.Profiles.Load().Value;
        Assert.Equal(("Biển Hiệu Mẫu", "Hà Nội"), (saved.Name, saved.Address));
        Assert.False(page.Find<ShopButton>("Lưu thông tin").Enabled);
        Assert.True(shop.Session.Prices.IsSample);
    });

    private static void Use(PageId page, bool hasData, Action<TestShop, ShopShell> work) => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        if (hasData)
            ShopSamples.Fill(shop.Session);
        var shell = new ShopShell(shop.Session);
        using var stage = new Stage(shell, Stage.SmallScreen);
        var start = Launcher.Start;
        try
        {
            shell.GoTo(page);
            WindowThread.WaitUntil(() => !shell.CurrentPage!.IsLoading);
            work(shop, shell);
            WindowThread.WaitUntil(() => !shell.CurrentPage!.IsLoading);
        }
        finally
        {
            Launcher.Start = start;
        }
    });

    private static void SendKey(Control control, Keys key)
    {
        const int keyDown = 0x0100;
        SendMessage(control.Handle, keyDown, (nint)key, 0);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern nint SendMessage(nint window, int message, nint wParam, nint lParam);

    private static void Edit(ShopGrid grid, DataGridViewCell cell, string text)
    {
        grid.CurrentCell = cell;
        Assert.True(grid.BeginEdit(true));
        grid.EditingControl!.Text = text;
        Assert.True(grid.EndEdit());
    }
}
