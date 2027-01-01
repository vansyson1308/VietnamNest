using OpenNest.Product;
using OpenNest.Product.Controls;

namespace VietnamNest.Shop.UiTests;

public sealed class ShellTests
{
    public static TheoryData<string, bool> Pages
    {
        get
        {
            var pages = new TheoryData<string, bool>();
            foreach (var page in ShopPages.All)
            {
                pages.Add(page.Id.ToString(), false);
                pages.Add(page.Id.ToString(), true);
            }
            return pages;
        }
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Page_Is_Clean_On_Small_And_Large_Screens(string page, bool hasData) => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        if (hasData)
            ShopSamples.Fill(shop.Session);
        var shell = new ShopShell(shop.Session);
        using var stage = new Stage(shell, Stage.SmallScreen);
        shell.GoTo(Enum.Parse<PageId>(page));
        WindowThread.WaitUntil(() => !shell.CurrentPage!.IsLoading);
        var name = $"{page.ToLowerInvariant()}-{(hasData ? "full" : "empty")}";
        stage.Shoot($"{name}-1366");
        LayoutCheck.AssertClean(shell);
        stage.Resize(Stage.LargeScreen);
        stage.Shoot($"{name}-1920");
        LayoutCheck.AssertClean(shell);
    });

    [Fact]
    public void F8_Hides_Costs_On_Every_Page() => WindowThread.Run(() =>
    {
        Assert.False(Privacy.HidesCosts);
        using var shop = new TestShop();
        var shell = new ShopShell(shop.Session);
        using var stage = new Stage(shell, Stage.SmallScreen);
        shell.GoTo(PageId.Home);
        var key = Message.Create(shell.Handle, 0x0100, (nint)Keys.F8, 0);
        Assert.True(shell.PreProcessMessage(ref key));
        Assert.True(Privacy.HidesCosts);
        Assert.True(shell.PreProcessMessage(ref key));
        Assert.False(Privacy.HidesCosts);
    });

    [Theory]
    [InlineData(false, null)]
    [InlineData(false, null, "--other")]
    [InlineData(true, "nest")]
    [InlineData(true, null, "--nest")]
    [InlineData(true, null, @"C:\don\bien.NEST")]
    public void WantsNestWindow_Reads_Arguments_And_Variable(bool expected, string? variable,
        params string[] arguments) =>
        Assert.Equal(expected, AppStart.WantsNestWindow(arguments, variable));
}
