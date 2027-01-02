using System.Diagnostics;
using System.Reflection;
using OpenNest.Help;
using OpenNest.Product;
using OpenNest.Product.Pages;
using OpenNest.Product.Pages.Signs.Dialogs;
using VietnamNest.Shop.Cutting.Export;
using VietnamNest.Shop.Orders;

namespace VietnamNest.Shop.UiTests;

/// <summary>The Vietnamese guide in help/vi, and how the app opens it.</summary>
public sealed class GuideTests
{
    private static readonly string Guide = FindGuide();

    /// <summary>Names of buttons, links and topics are right, and the pages are built from their sources.</summary>
    [Fact]
    public void Guide_Is_Built_And_Names_Things_As_The_App_Does()
    {
        var start = new ProcessStartInfo("python") { RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(Path.Combine(Guide, "build.py"));
        start.ArgumentList.Add("--kiem");
        start.Environment["PYTHONDONTWRITEBYTECODE"] = "1";
        start.StandardErrorEncoding = System.Text.Encoding.UTF8;
        using var check = Process.Start(start)!;
        var faults = check.StandardError.ReadToEnd();
        check.WaitForExit();
        Assert.True(check.ExitCode == 0, faults);
    }

    [Fact]
    public void Every_Topic_Of_The_App_Has_Its_Own_Page()
    {
        var topics = TextsOf(typeof(ShopHelp)).Concat(TextsOf(typeof(HelpTopics)))
            .Except([HelpTopics.DirectoryVariable, HelpTopics.Home]).ToList();
        Assert.True(topics.Count > 20);
        foreach (var topic in topics)
        {
            var page = HelpTopics.ResolvePage(Guide, topic);
            Assert.NotEqual("index.html", page);
            Assert.True(File.Exists(Path.Combine(Guide, HelpForm.PageFile(page))), $"{topic}: {page}");
        }
    }

    [Fact]
    public void F1_Opens_The_Guide_At_The_Page_On_Screen() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        var shell = new ShopShell(shop.Session);
        using var stage = new Stage(shell, Stage.SmallScreen);
        var asked = new List<string>();
        shell.HelpRequested += asked.Add;
        foreach (var page in ShopPages.All)
        {
            GoTo(shell, page.Id);
            var key = Message.Create(shell.Handle, 0x0100, (nint)Keys.F1, 0);
            Assert.True(shell.PreProcessMessage(ref key));
        }
        Assert.Equal([HelpTopics.Home, ShopHelp.Sign, ShopHelp.Laser, ShopHelp.Orders, ShopHelp.Offcuts,
            ShopHelp.Prices, ShopHelp.Shop], asked);
        ((LaserPage)GoTo(shell, PageId.Laser)).ShowTab(1);
        Assert.Equal(ShopHelp.FileCheck, shell.HelpTopic);
    });

    [Fact]
    public void F1_In_A_Dialog_Opens_The_Guide_At_What_It_Asks() => WindowThread.Run(() =>
    {
        var before = ShopHelp.Open;
        var asked = new List<string>();
        ShopHelp.Open = (_, topic) => asked.Add(topic);
        try
        {
            using var dialog = new RouterDialog("Formex 5 mm",
                new RouterSettings { Zero = RouterZero.SheetTop, ThicknessMm = 5 }, wasAsked: false);
            dialog.Show();
            var key = Message.Create(dialog.Handle, 0x0100, (nint)Keys.F1, 0);
            Assert.True(dialog.PreProcessMessage(ref key));
            Assert.Equal([ShopHelp.Router], asked);
        }
        finally
        {
            ShopHelp.Open = before;
        }
    });

    /// <summary>Pictures of the guide as Edge shows it, wide and narrow, for someone to look at.</summary>
    [Fact]
    public void Guide_Opens_In_A_Browser_From_Its_Folder()
    {
        var folder = Environment.GetEnvironmentVariable("SHOP_SHOTS");
        if (string.IsNullOrEmpty(folder) || FindEdge() is not { } edge)
            return;
        Directory.CreateDirectory(folder);
        foreach (var page in Directory.GetFiles(Guide, "*.html"))
        {
            var name = Path.GetFileNameWithoutExtension(page);
            Shoot(name, "--window-size=1100,3600");
            if (name is "lam-bien" or "index")
                Shoot($"{name}-hep", "--window-size=620,1400");
            Assert.True(File.Exists(Path.Combine(folder, $"guide-{name}.png")), name);

            void Shoot(string shot, string size) => Run(edge, page, size, "--hide-scrollbars",
                $"--screenshot={Path.Combine(folder, $"guide-{shot}.png")}");
        }
    }

    private static void Run(string edge, string page, params string[] options)
    {
        var profile = Directory.CreateTempSubdirectory("vietnamnest-guide-");
        try
        {
            var start = new ProcessStartInfo(edge) { UseShellExecute = false };
            foreach (var option in options.Concat(["--headless=new", "--disable-gpu", "--no-first-run",
                $"--user-data-dir={profile.FullName}", new Uri(page).AbsoluteUri]))
                start.ArgumentList.Add(option);
            using var browser = Process.Start(start)!;
            Assert.True(browser.WaitForExit(60_000), $"Edge did not finish {Path.GetFileName(page)}.");
        }
        finally
        {
            try
            {
                profile.Delete(recursive: true);
            }
            catch (IOException)
            {
                // Edge may take a moment to let go; the folder is temporary anyway.
            }
        }
    }

    private static ShopPage GoTo(ShopShell shell, PageId page)
    {
        shell.GoTo(page);
        WindowThread.WaitUntil(() => !shell.CurrentPage!.IsLoading);
        return shell.CurrentPage!;
    }

    private static IEnumerable<string> TextsOf(Type type) =>
        type.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!);

    private static string? FindEdge() =>
        new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles }
            .Select(Environment.GetFolderPath)
            .Select(place => Path.Combine(place, "Microsoft", "Edge", "Application", "msedge.exe"))
            .FirstOrDefault(File.Exists);

    private static string FindGuide()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var guide = Path.Combine(folder.FullName, "help", "vi");
            if (File.Exists(Path.Combine(guide, "build.py")))
                return guide;
        }
        throw new DirectoryNotFoundException("The guide's folder help/vi is not above the tests.");
    }
}
