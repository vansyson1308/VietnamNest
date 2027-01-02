using OpenNest.Product;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.UiTests;

public sealed class DialogTests
{
    [Fact]
    public void AddOffcutDialog_Draws_The_Piece_And_Says_What_Is_Missing() => WindowThread.Run(() =>
    {
        using var dialog = new AddOffcutDialog(SamplePrices.Create(), null);
        dialog.Show();
        Press(dialog, "Thêm vào kho");
        Assert.True(dialog.Visible);
        Look(dialog, "offcut-empty");
        foreach (var (name, value) in new[] { ("Dài", "900"), ("Rộng", "600") })
            Find<NumberBox>(dialog, name).Input.Text = value;
        Assert.Equal(540_000, dialog.Shape!.Area, 3);
        Look(dialog, "offcut-rectangle");
    });

    [Fact]
    public void Dialogs_Are_Clean() => WindowThread.Run(() =>
    {
        using var shop = new TestShop();
        var build = shop.Session.DraftSign(ShopSamples.SpecOf("CÀ PHÊ AN"), new Customer()).Build;
        using var material = new AddMaterialDialog();
        using var template = new TemplateDialog([build]);
        using var question = new MessageDialog(
            "Bảng giá đã sửa nhưng chưa lưu. Lưu trước khi chuyển trang?", "Lưu", "Ở lại", "Không lưu");
        using var shelf = new ShelfDialog(
            [shop.Session.Offcuts.Add(ShopSamples.Acrylic, Shapes.Region.Rectangle(0, 0, 500, 400), "Kệ 1")]);
        foreach (var (dialog, name) in new (Form, string)[]
            { (material, "material"), (template, "template"), (question, "question"), (shelf, "shelf") })
        {
            dialog.Show();
            Look(dialog, name);
            dialog.Hide();
        }
    });

    private static void Look(Form dialog, string name)
    {
        Stage.Shoot(dialog, $"dialog-{name}");
        LayoutCheck.AssertClean(dialog);
    }

    private static void Press(Form dialog, string text) => Find<ShopButton>(dialog, text).PerformClick();

    private static T Find<T>(Control root, string name) where T : Control => root.Find<T>(name);
}
