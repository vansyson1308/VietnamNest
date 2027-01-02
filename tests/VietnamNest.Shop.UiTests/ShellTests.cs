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

    /// <summary>
    /// What an app gets of a 1920 screen at 150 % text, of an old 1024 screen, and of a 1366 one at 125 %.
    /// </summary>
    [Theory]
    [InlineData(1280, 649)]
    [InlineData(1024, 697)]
    [InlineData(1093, 543)]
    public void Pages_Are_Clean_On_A_Laptop_With_Enlarged_Text(int width, int height) => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        ShopSamples.Fill(shop.Session);
        var shell = new ShopShell(shop.Session);
        using var stage = new Stage(shell, new Size(width, height));
        var problems = new List<string>();
        foreach (var page in ShopPages.All)
        {
            shell.GoTo(page.Id);
            WindowThread.WaitUntil(() => !shell.CurrentPage!.IsLoading);
            stage.Shoot($"{page.Id.ToString().ToLowerInvariant()}-full-{width}");
            problems.AddRange(LayoutCheck.Problems(shell));
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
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
