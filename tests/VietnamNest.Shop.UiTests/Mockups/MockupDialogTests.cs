using System.Runtime.CompilerServices;
using System.Drawing.Imaging;
using OpenNest.Product;
using OpenNest.Product.Pages;
using OpenNest.Product.Pages.Mockups;
using OpenNest.Product.Pages.Signs.Model;
using PdfSharp.Pdf.IO;
using VietnamNest.Shop.Mockups;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Storage;

namespace VietnamNest.Shop.UiTests.Mockups;

/// <summary>A sign on a photo of a house: what a shop drags and types, what it gets, and how it looks.</summary>
public sealed class MockupDialogTests
{
    private static readonly Size SmallDialog = new(1318, 690);
    private static readonly Size LargeDialog = new(1872, 1000);

    /// <summary>Pictures for someone to look at: every kind of sign, by day and at night.</summary>
    [Fact]
    public void Every_Kind_Of_Sign_Is_Pictured_On_A_House() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        var on = MockupSamples.Fitted(MockupSamples.Street);
        (string Name, SignSpec Spec)[] signs =
        [
            ("mica-do", MockupSamples.SpecOf(shop, 1, "đỏ")), ("mica-trang", MockupSamples.SpecOf(shop, 0)),
            ("inox-mica", MockupSamples.SpecOf(shop, 2)), ("hat-chan", MockupSamples.SpecOf(shop, 3)),
            ("vang-guong", Golden(MockupSamples.SpecOf(shop, 3, "", "KIM BẢO", 640))),
            ("ton", MockupSamples.SpecOf(shop, 4, "xanh dương")),
            ("mica-formex", MockupSamples.SpecOf(shop, 5, "xanh lá")), ("alu", MockupSamples.SpecOf(shop, 6)),
            ("nen", MockupSamples.SpecOf(shop, 1, "vàng", "PHỞ GIA TRUYỀN", 290) with
            {
                Panel = new PanelSpec(3900, 850, "alu-trong-nha-3"),
            }),
        ];
        foreach (var (name, spec) in signs)
        {
            foreach (var isNight in new[] { false, true })
            {
                using var picture = MockupSamples.Draw(shop, spec, on with { IsNight = isNight });
                MockupSamples.Keep(picture, $"mockup-{name}-{(isNight ? "dem" : "ngay")}");
            }
        }

        static SignSpec Golden(SignSpec spec) => spec with
        {
            Construction = spec.Construction with
            {
                Layers = spec.Construction.Layers.Select(layer => layer.Role == LayerRole.Face
                    ? layer with { MaterialId = "inox-vang-guong-0.8" } : layer).ToList(),
            },
        };
    });

    [Fact]
    public void Every_Step_Is_Clean_And_Pictured() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        ShopSamples.Fill(shop.Session);
        using var stage = Open(shop, MockupSamples.SpecOf(shop, 1, "đỏ"), null);
        var dialog = stage.Dialog;
        Look("start");
        dialog.OpenPhoto(MockupSamples.PhotoFile(shop));
        Wait(dialog);
        Look("1-wall-first");
        Fit(dialog);
        Look("1-wall");
        dialog.Canvas.Press(OnScreen(dialog, dialog.Desk!.Mockup.Frame.TopLeft));
        Look("1-loupe", isWide: false);
        dialog.Canvas.Release();
        dialog.Use(MockupTool.Sign);
        Wait(dialog);
        Look("2-sign");
        var corner = OnScreen(dialog, dialog.Desk.SignCorners()[1]);
        dialog.Canvas.Press(corner);
        dialog.Canvas.DragTo(corner + new Size(26, -6));
        Look("2-resizing", isWide: false);
        dialog.Canvas.Release();
        Wait(dialog);
        Look("2-larger");
        dialog.Desk.Edit(mockup => mockup with { IsNight = true });
        Wait(dialog);
        Look("2-night");
        dialog.Desk.Edit(mockup => mockup with { IsNight = false });
        dialog.Use(MockupTool.Cover);
        Brush(dialog, Enumerable.Range(0, 40).Select(i => MockupSamples.Street.CableAt(-200 + i * 110)).ToList());
        Wait(dialog);
        Look("3-cover");

        void Look(string name, bool isWide = true)
        {
            stage.Resize(SmallDialog);
            Wait(dialog);
            Stage.Shoot(dialog, $"mockup-dialog-{name}-1366");
            LayoutCheck.AssertClean(dialog);
            if (!isWide)
                return;
            stage.Resize(LargeDialog);
            Wait(dialog);
            Stage.Shoot(dialog, $"mockup-dialog-{name}-1920");
            LayoutCheck.AssertClean(dialog);
            stage.Resize(SmallDialog);
        }
    });

    [Fact]
    public void Four_Drags_And_One_Number_Give_The_True_Size() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        using var stage = Open(shop, MockupSamples.SpecOf(shop, 1, "đỏ"), null);
        var dialog = stage.Dialog;
        dialog.OpenPhoto(MockupSamples.PhotoFile(shop));
        Wait(dialog);
        var desk = dialog.Desk!;
        Assert.False(desk.IsToScale);
        Fit(dialog);
        // The mouse hits whole pixels of a picture shown at half its size, which a hand does not beat either.
        Assert.InRange(desk.View!.HeightMm, 1300 * 0.98, 1300 * 1.02);
        Assert.InRange(desk.View.WidthMm, 4100 * 0.99, 4100 * 1.01);

        desk.Undo();
        Assert.False(desk.IsToScale);
        dialog.Wall.Length.Input.Text = "3660";
        Assert.True(desk.SetOtherSide(1300));
        Assert.Equal(1300, desk.View!.HeightMm, 3);
        Assert.False(desk.SetOtherSide(90_000));
    });

    [Fact]
    public void A_Larger_Sign_On_The_Photo_Can_Become_The_Size_In_The_Order() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        var spec = MockupSamples.SpecOf(shop, 1, "đỏ", "AN", 500);
        using var stage = Open(shop, spec, Stored(shop));
        var dialog = stage.Dialog;
        Wait(dialog);
        var desk = dialog.Desk!;
        var before = desk.Size;
        Assert.True(desk.IsOrderSize);
        var (center, corner) = (OnScreen(dialog, desk.View!.Project(desk.View.WidthMm / 2, desk.View.HeightMm / 2)),
            OnScreen(dialog, desk.SignCorners()[1]));
        dialog.Canvas.Press(corner);
        dialog.Canvas.DragTo(corner + new Size((corner.X - center.X) / 2, (corner.Y - center.Y) / 2));
        dialog.Canvas.Release();
        Assert.InRange(desk.Mockup.Scale, 1.4, 1.6);
        Assert.Equal(spec, dialog.Spec);

        var shown = desk.Size;
        dialog.Place.TakeSize.PerformClick();
        Assert.True(desk.IsOrderSize);
        Assert.InRange(desk.Size.Width / shown.Width, 0.995, 1.005);
        Assert.InRange(dialog.Spec.Lines[0].CapHeightMm, 700, 800);
        desk.Undo();
        desk.Undo();
        Assert.Equal(before, desk.Size);
        Assert.Equal(spec, dialog.Spec);
        Wait(dialog);
    });

    [Fact]
    public void Picture_Is_Written_For_The_Customer() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        ShopSamples.Fill(shop.Session);
        using var stage = Open(shop, MockupSamples.SpecOf(shop, 1, "đỏ"), Stored(shop));
        var dialog = stage.Dialog;
        Wait(dialog);
        var path = Path.Combine(shop.Session.Folder.Root, "gui-khach.jpg");
        dialog.SavePicture(path);
        Wait(dialog);
        using var picture = new Bitmap(path);
        Assert.Equal(ImageFormat.Jpeg, picture.RawFormat);
        Assert.Equal(MockupSamples.Street.Width, picture.Width);
        // The strip with the shop's name comes on top of the photo's own height.
        Assert.InRange(picture.Height, MockupSamples.Street.Height + 28, MockupSamples.Street.Height + 80);
        MockupSamples.Keep(picture, "mockup-gui-khach");
    });

    [Fact]
    public void Mockup_Is_Saved_With_The_Order_And_Printed_In_The_Quote() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        ShopSamples.Fill(shop.Session);
        using var stage = new Stage(new ShopShell(shop.Session), Stage.SmallScreen);
        var shell = (ShopShell)stage.Content;
        shell.GoTo(PageId.Sign);
        var page = (SignPage)shell.CurrentPage!;
        WindowThread.WaitUntil(() => page.FontsReady.IsCompleted);
        page.Desk.Edit(input => input.WithSpec(_ => MockupSamples.SpecOf(shop, 1, "đỏ")));
        WindowThread.WaitUntil(() => !page.Desk.IsWorking);
        var mockup = Stored(shop);
        page.Keep(mockup, page.Desk.Input.Item.Spec);
        var order = page.Desk.Save();
        Assert.False(page.Desk.HasUnsavedWork);

        var read = shop.Session.Orders.Load(order.Number);
        Assert.Equal(mockup.Frame, Assert.Single(read.Mockups).Mockup.Frame);
        Assert.Equal(mockup.Ruler, SignStart.From(read).Item.Mockup!.Ruler);
        var prints = new OrderPrints(shop.Session);
        Assert.Equal(2, PagesOf(prints.Write(PrintKind.Quote, read)));
        var without = read with { Mockups = [new OrderMockup(0, mockup with { IsInQuote = false })] };
        Assert.Equal(1, PagesOf(prints.Write(PrintKind.Quote, without)));
        var lost = read with { Mockups = [new OrderMockup(0, mockup with { Photo = new string('0', 24) + ".jpg" })] };
        Assert.Equal(1, PagesOf(prints.Write(PrintKind.Quote, lost)));

        page.Keep(null, page.Desk.Input.Item.Spec);
        Assert.Null(page.Desk.Input.Item.Mockup);
        Assert.True(page.Desk.HasUnsavedWork);
        page.Desk.Undo();
        Assert.Equal(mockup, page.Desk.Input.Item.Mockup);

        static int PagesOf(string path)
        {
            using var pdf = PdfReader.Open(path, PdfDocumentOpenMode.Import);
            return pdf.PageCount;
        }
    });

    [Theory]
    [InlineData(1, 40, 20)]
    [InlineData(3, 40, 20)]
    [InlineData(6, 20, 40)]
    [InlineData(8, 20, 40)]
    public void Open_Turns_A_Photo_The_Way_The_Phone_Was_Held(int orientation, int width, int height)
    {
        using var picture = new Bitmap(40, 20);
        using (var graphics = Graphics.FromImage(picture))
        {
            graphics.Clear(Color.White);
            // What is up in the real world ends up in another corner for each way of holding the phone.
            var at = orientation switch { 1 => new Point(0, 0), 3 => new(30, 10), 6 => new(0, 10), _ => new(30, 0) };
            graphics.FillRectangle(Brushes.Black, new Rectangle(at, new Size(10, 10)));
        }
        Note(picture, 0x0112, orientation);
        Note(picture, 0xA405, 24);
        using var stream = new MemoryStream();
        picture.Save(stream, ImageFormat.Jpeg);
        var opened = PhotoFiles.Open(stream.ToArray());
        Assert.Equal((width, height), (opened.Image.Width, opened.Image.Height));
        Assert.Equal(24, opened.Focal35Mm);
        Assert.InRange(opened.Image.Pixels[(4 * width + 4) * 4], 0, 60);
        Assert.InRange(opened.Image.Pixels[^4], 200, 255);
    }

    [Fact]
    public void Open_Says_What_To_Do_With_A_File_That_Is_No_Photo()
    {
        var error = Assert.Throws<ShopDataException>(() => PhotoFiles.Open([1, 2, 3, 4]));
        Assert.Contains("Chọn ảnh khác", error.Message);
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.heic");
        File.WriteAllText(path, "not a photo");
        try
        {
            Assert.Contains("Zalo", Assert.Throws<ShopDataException>(() => PhotoFiles.Open(path)).Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static DialogStage Open(TestShop shop, SignSpec spec, SignMockup? mockup) =>
        new(new MockupDialog(shop.Session, MockupSamples.Build(shop, spec), mockup,
            changed => MockupSamples.Build(shop, changed)));

    private static SignMockup Stored(TestShop shop) => MockupSamples.Fitted(MockupSamples.Street,
        shop.Session.Photos.Add(File.ReadAllBytes(MockupSamples.PhotoFile(shop))));

    private static void Wait(MockupDialog dialog)
    {
        WindowThread.WaitUntil(() => !dialog.IsWorking);
        WindowThread.Settle();
    }

    /// <summary>Drags the corners and the ruler to where they belong and types the door's width.</summary>
    private static void Fit(MockupDialog dialog)
    {
        var target = MockupSamples.Fitted(MockupSamples.Street);
        // Far corners first, so that no step folds the frame.
        foreach (var i in new[] { 2, 3, 0, 1 })
            Drag(dialog, () => dialog.Desk!.Mockup.Frame.Corners()[i], target.Frame.Corners()[i]);
        Drag(dialog, () => dialog.Desk!.Mockup.Ruler.From, target.Ruler.From);
        Drag(dialog, () => dialog.Desk!.Mockup.Ruler.To, target.Ruler.To);
        dialog.Wall.Length.Input.Text = "3660";
        Wait(dialog);
    }

    private static void Drag(MockupDialog dialog, Func<PixelPoint> handle, PixelPoint to)
    {
        dialog.Canvas.Press(OnScreen(dialog, handle()));
        dialog.Canvas.DragTo(OnScreen(dialog, to));
        dialog.Canvas.Release();
        Assert.InRange(handle().DistanceTo(to), 0, 3);
    }

    private static void Brush(MockupDialog dialog, IReadOnlyList<PixelPoint> along)
    {
        dialog.Canvas.Press(OnScreen(dialog, along[0]));
        foreach (var point in along)
            dialog.Canvas.DragTo(OnScreen(dialog, point));
        dialog.Canvas.Release();
        Assert.Single(dialog.Desk!.Mockup.Covers);
    }

    private static Point OnScreen(MockupDialog dialog, PixelPoint at) => Point.Round(dialog.Canvas.ToScreen(at));

    private static void Note(Bitmap picture, int id, int value)
    {
        var item = (PropertyItem)RuntimeHelpers.GetUninitializedObject(typeof(PropertyItem));
        (item.Id, item.Type, item.Len, item.Value) = (id, 3, 2, BitConverter.GetBytes((ushort)value));
        picture.SetPropertyItem(item);
    }

    /// <summary>The window as a part of a larger one, for Windows keeps real ones within the screen.</summary>
    private sealed class DialogStage : IDisposable
    {
        private readonly Stage stage;

        public DialogStage(MockupDialog dialog)
        {
            Dialog = dialog;
            (dialog.TopLevel, dialog.FormBorderStyle) = (false, FormBorderStyle.None);
            // Else Windows keeps even a part of a window within the screen.
            dialog.MaximumSize = new Size(4000, 3000);
            stage = new Stage(dialog, SmallDialog);
            dialog.Show();
            WindowThread.Settle();
        }

        public MockupDialog Dialog { get; }

        public void Resize(Size size) => stage.Resize(size);

        public void Dispose() => stage.Dispose();
    }
}
