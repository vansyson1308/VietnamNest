using System.Diagnostics;
using System.Runtime.ExceptionServices;
using OpenNest.Product;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages;
using OpenNest.Product.Pages.Laser;
using VietnamNest.Shop.LaserQuotes;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.UiTests;

public sealed class LaserPageTests
{
    private const string Flange = "mặt bích inox304 3mm x10.dxf";

    [Fact]
    public void From_Files_To_Cut_Order() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        using var work = new TestFiles();
        using var bench = new Bench(shop);
        var (page, desk) = (bench.Page, bench.Page.Desk);

        page.AddFiles([work.Copy(Flange), work.Copy("repeats.dxf", "nắp hộp thép 2mm.dxf"),
            work.Copy("broken.dxf", "ke góc thép 5mm sl4.dxf"), work.Copy("inch.dxf", "tấm đế.dxf"),
            work.Write("ảnh chụp.jpg", "không phải ảnh")]);
        bench.WaitForFiles(5);
        bench.Shoot("laser-1-files");
        Assert.Equal(RowState.Unreadable, desk.View.Rows[^1].State);
        Assert.Equal(LaserStep.ChooseMaterials, desk.View.Next);

        bench.ShowTab(1);
        bench.Shoot("laser-2-inspect");
        desk.ChangeReading(desk.Draft.Files[3].Id, choices => choices with { Scale = 25.4 });
        bench.WaitForFiles(5);
        desk.SetMaterial(desk.Draft.Files[3].Rows.Select(row => row.Id).ToList(), "thep-3");
        desk.ConfirmGuesses();
        desk.Edit(draft => draft with
        {
            Customer = new Customer { Name = "Cơ khí Acme", Phone = "0900 000 000" },
            DueOn = new DateOnly(2027, 1, 20),
            Extras = [QuoteBuilder.Extra("Chấn 4 đường", 80_000)],
        });
        bench.ShowTab(0);
        bench.Shoot("laser-3-ready");
        Assert.Equal(LaserStep.LayOut, desk.View.Next);

        page.LayOut();
        bench.Wait(() => desk.Layout is not null, 120);
        bench.Shoot("laser-4-sheets");

        page.SaveAndPrint();
        bench.Wait(() => bench.Opened.Count > 0);
        Assert.True(new FileInfo(bench.Opened[0]).Length > 1000);
        Assert.Equal(LaserStep.ExportCutting, desk.View.Next);
        Assert.Equal(desk.View.Quote.TotalVnd, shop.Session.Orders.Load(desk.Order!.Number).Quote.TotalVnd);
        Assert.Contains(VietnameseMoney.Format(desk.View.Quote.TotalVnd), page.MessageText());

        page.ExportTo(work.Folder("cắt"), shop.Session.DefaultMachines(desk.Layout!, desk.Order.Number), true);
        bench.Wait(() => desk.Order.Status == OrderStatus.InProduction);
        Assert.NotEmpty(Directory.GetFiles(work.Folder("cắt"), "*.dxf"));

        page.FinishCut();
        Assert.Equal(OrderStatus.Cut, desk.Order.Status);
        Assert.Equal(desk.KeptOffcuts.Count, shop.Session.Offcuts.Load().Value.Items.Count);
        bench.Shoot("laser-5-cut");

        bench.Click("Hoàn tác Đã cắt");
        Assert.Equal(OrderStatus.InProduction, desk.Order.Status);
        Assert.Empty(shop.Session.Offcuts.Load().Value.Items);
    });

    [Fact]
    public void Two_Hundred_Files_Keep_The_Window_Alive() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        using var work = new TestFiles();
        using var bench = new Bench(shop);

        bench.Page.AddFiles(Enumerable.Range(1, 200)
            .Select(i => work.Copy("curves.dxf", $"chi tiết {i:000} thép 3mm x{i}.dxf")).ToList());
        var longest = bench.WaitForFiles(200);
        bench.Shoot("laser-200-files");
        Assert.True(longest < 700, $"The window froze for {longest} ms.");

        var watch = Stopwatch.StartNew();
        bench.Page.Desk.SetQuantity([bench.Page.Desk.Draft.Files[0].Rows[0].Id], 7);
        Application.DoEvents();
        Assert.True(watch.ElapsedMilliseconds < 500, $"One change took {watch.ElapsedMilliseconds} ms.");
    });

    [Fact]
    public void Stopping_Ends_The_Reading() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        using var work = new TestFiles();
        using var bench = new Bench(shop);
        bench.Page.AddFiles(Enumerable.Range(1, 200).Select(i => work.Copy("curves.dxf", $"{i}.dxf")).ToList());
        bench.Wait(() => bench.Page.IsBusy);

        bench.Click("Huỷ");
        bench.Wait(() => !bench.Page.IsBusy);

        Assert.InRange(bench.Page.Desk.Draft.Files.Count, 0, 199);
        Assert.DoesNotContain(bench.Page.Desk.Draft.Files, file => file.IsReading);
    });

    [Fact]
    public void A_Draft_Comes_Back_After_The_App_Closed() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        using var work = new TestFiles();
        using (var bench = new Bench(shop))
        {
            bench.Page.AddFiles([work.Copy(Flange)]);
            bench.WaitForFiles(1);
            bench.Page.Desk.Edit(draft => draft with { Customer = new Customer { Name = "Acme" } });
            Assert.True(bench.Page.CanClose());
        }

        using var again = new Bench(shop);
        again.Wait(() => again.Page.Desk.Draft.Files.Count == 1);

        Assert.Equal("Acme", again.Page.Desk.Draft.Customer.Name);
        Assert.Equal(10, again.Page.Desk.Draft.Rows.Single().Quantity);
        again.ShowTab(1);
        again.Shoot("laser-inspect-draft");
    });

    [Fact]
    public void A_Saved_Order_Opens_Again_As_It_Was() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        using var work = new TestFiles();
        long total;
        using (var bench = new Bench(shop))
        {
            bench.Page.AddFiles([work.Copy(Flange)]);
            bench.WaitForFiles(1);
            bench.Page.Desk.ConfirmGuesses();
            bench.Page.Save();
            total = bench.Page.Desk.View.Quote.TotalVnd;
        }

        using var again = new Bench(shop);
        again.Page.OpenOrder(shop.Session.Orders.Load(shop.Session.Orders.List().Orders.Single().Number));

        Assert.Equal(total, again.Page.Desk.View.Quote.TotalVnd);
        Assert.False(again.Page.Desk.View.IsChanged);
        again.ShowTab(1);
        again.Shoot("laser-inspect-order");
    });

    [Fact]
    public void Dialogs_Are_Clean() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        using var work = new TestFiles();
        using var bench = new Bench(shop);
        bench.Page.AddFiles([work.Copy(Flange), work.Copy("repeats.dxf", "chữ alu 3mm.dxf")]);
        bench.WaitForFiles(2);
        bench.Page.Desk.ConfirmGuesses();
        bench.Page.LayOut();
        bench.Wait(() => bench.Page.Desk.Layout is not null, 120);

        using var export = new ExportDialog(shop.Session, bench.Page.Desk.Layout!, "BG-2701-001", @"D:\Cat");
        Look(export, "laser-dialog-export");
        using var extra = new ExtraDialog();
        Look(extra, "laser-dialog-extra");
    });

    private static void Look(Form dialog, string name)
    {
        dialog.Show();
        WindowThread.Settle();
        Stage.Shoot(dialog, name);
        LayoutCheck.AssertClean(dialog);
        dialog.Close();
    }

    /// <summary>The laser page in the shop window, with what it would open in Windows caught.</summary>
    private sealed class Bench : IDisposable
    {
        private readonly ShopShell shell;
        private readonly Stage stage;
        private readonly Action<string> start = Launcher.Start;
        private readonly Func<string, DialogResult>? answer = Ui.Answer;
        private Exception? failure;

        public Bench(TestShop shop)
        {
            // Windows Forms takes its context away after every DoEvents, and awaited work would then go on
            // beside the window's thread.
            WindowsFormsSynchronizationContext.AutoInstall = false;
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            // Windows would show a dialog that nobody closes, and the test would wait for ever.
            Application.ThreadException += Catch;
            Ui.Answer = text => throw new InvalidOperationException($"The page said: {text}");
            shell = new ShopShell(shop.Session);
            stage = new Stage(shell, Stage.SmallScreen);
            shell.GoTo(PageId.Laser);
            Page = (LaserPage)shell.CurrentPage!;
            Page.ExportShown = (_, _) => { };
            Launcher.Start = Opened.Add;
            Settle();
        }

        public LaserPage Page { get; }
        public List<string> Opened { get; } = [];

        /// <summary>Waits like <see cref="WindowThread.WaitUntil"/>, and fails at once when the page does.</summary>
        public void Wait(Func<bool> condition, int seconds = 30) => WindowThread.WaitUntil(() =>
        {
            ThrowFailure();
            return condition();
        }, seconds);

        /// <summary>Waits until every file is read; returns the longest the window did not answer, in ms.</summary>
        public long WaitForFiles(int count)
        {
            var longest = 0L;
            var watch = Stopwatch.StartNew();
            Wait(() =>
            {
                longest = Math.Max(longest, watch.ElapsedMilliseconds);
                watch.Restart();
                var files = Page.Desk.Draft.Files;
                return files.Count == count && !files.Any(file => file.IsReading) && !Page.IsBusy;
            }, 120);
            return longest;
        }

        /// <summary>Pictures of both screen sizes, each checked for cut-off or covered texts.</summary>
        public void Shoot(string name)
        {
            Settle();
            stage.Shoot($"{name}-1366");
            LayoutCheck.AssertClean(shell);
            stage.Resize(Stage.LargeScreen);
            stage.Shoot($"{name}-1920");
            LayoutCheck.AssertClean(shell);
            stage.Resize(Stage.SmallScreen);
        }

        public void ShowTab(int index)
        {
            Page.ShowTab(index);
            Settle();
        }

        public void Dispose()
        {
            Launcher.Start = start;
            Ui.Answer = answer;
            Application.ThreadException -= Catch;
            stage.Dispose();
        }

        public void Click(string text)
        {
            var button = Of<ShopButton>().Single(button => button.Visible && button.Text == text);
            Assert.True(button.Enabled, $"{button.Text} is off.");
            button.PerformClick();
            Settle();
        }

        private void Settle()
        {
            WindowThread.Settle();
            ThrowFailure();
        }

        private void Catch(object sender, ThreadExceptionEventArgs e) => failure ??= e.Exception;

        private void ThrowFailure()
        {
            if (failure is not null)
                ExceptionDispatchInfo.Throw(failure);
        }

        private IEnumerable<T> Of<T>() => Descendants(shell).OfType<T>();

        private static IEnumerable<Control> Descendants(Control root) =>
            root.Controls.Cast<Control>().SelectMany(Descendants).Prepend(root);
    }

    /// <summary>Customer files in a temporary folder, under names a customer would give them.</summary>
    private sealed class TestFiles : IDisposable
    {
        private static readonly string Samples = FindSamples();
        private readonly string root = Path.Combine(Path.GetTempPath(), $"khach-{Guid.NewGuid():N}");

        public TestFiles() => Directory.CreateDirectory(root);

        public string Copy(string sample, string? name = null)
        {
            var path = Folder(name ?? sample);
            File.Copy(Path.Combine(Samples, sample), path);
            return path;
        }

        public string Write(string name, string text)
        {
            File.WriteAllText(Folder(name), text);
            return Folder(name);
        }

        public string Folder(string name) => Path.Combine(root, name);

        public void Dispose() => Directory.Delete(root, recursive: true);

        private static string FindSamples()
        {
            for (var at = new DirectoryInfo(AppContext.BaseDirectory); at is not null; at = at.Parent)
            {
                var samples = Path.Combine(at.FullName, "tests", "VietnamNest.Shop.Tests", "Importing", "Samples");
                if (Directory.Exists(samples))
                    return samples;
            }
            throw new DirectoryNotFoundException("Samples");
        }
    }
}
