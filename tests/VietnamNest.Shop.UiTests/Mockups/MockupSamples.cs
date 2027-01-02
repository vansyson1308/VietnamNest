using OpenNest.Product.Pages.Mockups;
using OpenNest.Product.Pages.Signs.Model;
using VietnamNest.Shop.Mockups;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Tests.Mockups;

namespace VietnamNest.Shop.UiTests.Mockups;

/// <summary>A sign as a shop would type it, and the made-up street to hang it in.</summary>
internal static class MockupSamples
{
    public static readonly StreetPhoto Street = StreetPhoto.Usual(1600, 1200);

    public static SignSpec SpecOf(TestShop shop, int kind, string color = "", string text = "CÀ PHÊ AN",
        double height = 520)
    {
        var construction = SignConstructions.Defaults(shop.Session.Prices)[kind];
        return new SignSpec
        {
            Construction = construction,
            FaceColor = color,
            Lines = [new SignLine { Text = text, Font = shop.BoldFont, CapHeightMm = height }],
        };
    }

    public static SignBuild Build(TestShop shop, SignSpec spec) =>
        shop.Session.DraftSign(spec, new Customer()).Build;

    /// <summary>The corners between slab and ledge, and the door as the known length.</summary>
    public static SignMockup Fitted(StreetPhoto street, string photo = "") => new()
    {
        Photo = photo,
        PhotoWidth = street.Width,
        PhotoHeight = street.Height,
        Frame = street.FrameOf(200, 3100, 4300, 4400),
        Ruler = new KnownLength(street.Project(420, 2600), street.Project(4080, 2600), 3660),
    };

    public static string PhotoFile(TestShop shop)
    {
        using var picture = PhotoFiles.ToBitmap(Street.Take());
        var path = Path.Combine(shop.Session.Folder.Root, "mat-tien.jpg");
        File.WriteAllBytes(path, PhotoFiles.ToJpeg(picture));
        return path;
    }

    public static void Keep(Bitmap picture, string name)
    {
        if (Environment.GetEnvironmentVariable("SHOP_SHOTS") is not { Length: > 0 } folder)
            return;
        Directory.CreateDirectory(folder);
        picture.Save(Path.Combine(folder, $"{name}.png"), System.Drawing.Imaging.ImageFormat.Png);
    }

    public static Bitmap Draw(TestShop shop, SignSpec spec, SignMockup mockup)
    {
        var build = Build(shop, spec);
        var drawn = MockupRenderer.Render(Street.Take(), mockup, build,
            MockupDesk.LookOf(build, shop.Session.Prices));
        return PhotoFiles.ToBitmap(drawn!);
    }
}
