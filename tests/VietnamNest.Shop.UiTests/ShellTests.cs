using OpenNest.Product;

namespace VietnamNest.Shop.UiTests;

public sealed class ShellTests
{
    public static IEnumerable<object[]> Pages => ShopPages.All.Select(page => new object[] { page.Id.ToString() });

    [Theory]
    [MemberData(nameof(Pages))]
    public void Page_Is_Clean_On_Small_And_Large_Screens(string page) => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        var shell = new ShopShell(shop.Session);
        using var stage = new Stage(shell, Stage.SmallScreen);
        shell.GoTo(Enum.Parse<PageId>(page));
        stage.Shoot($"{page.ToLowerInvariant()}-empty-1366");
        LayoutCheck.AssertClean(shell);
        stage.Resize(Stage.LargeScreen);
        stage.Shoot($"{page.ToLowerInvariant()}-empty-1920");
        LayoutCheck.AssertClean(shell);
    });

    [Theory]
    [InlineData(false, null)]
    [InlineData(false, null, "--other")]
    [InlineData(true, "nest")]
    [InlineData(true, null, "--nest")]
    [InlineData(true, null, @"C:\don\bien.NEST")]
    public void WantsNestWindow_Reads_Arguments_And_Variable(bool expected, string? variable, params string[] arguments) =>
        Assert.Equal(expected, AppStart.WantsNestWindow(arguments, variable));
}
