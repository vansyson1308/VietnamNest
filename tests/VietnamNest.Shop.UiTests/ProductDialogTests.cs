using System.Security.Cryptography;
using OpenNest.Localization;
using OpenNest.Product;
using VietnamNest.Shop.Licensing;

namespace VietnamNest.Shop.UiTests;

public sealed class ProductDialogTests
{
    private const string Computer = "7K2M-9QXA";

    [Fact]
    public void About_Shows_The_Credit_And_Asks_A_Test_Copy_For_No_Key() => WindowThread.Run(() =>
    {
        using var dialog = new AboutDialog(@"C:\Users\Xuong Bien Anh Duong\AppData\Roaming\VietnamNest\xuong");
        Open(dialog, "about-test-copy");
        Assert.Contains(TextsIn(dialog), text => text.Contains("Copyright (c) 2026 AJ Isaacs"));
        Assert.DoesNotContain(TextsIn(dialog), text => text.Contains("Mã máy"));
    });

    [Fact]
    public void About_And_Key_Dialogs_Show_The_Computer_Code_In_A_Trial() => WithTrial(daysUsed: 3, _ =>
    {
        using var about = new AboutDialog(@"C:\Users\An\AppData\Roaming\VietnamNest\xuong");
        Open(about, "about-trial");
        using var key = new LicenseKeyDialog();
        Open(key, "license-key");
        foreach (var dialog in new Form[] { about, key })
            Assert.Contains(TextsIn(dialog), text => text.Contains(Computer));
    });

    [Fact]
    public void Key_Dialog_Says_What_Is_Wrong_And_Takes_A_Good_Key() => WithTrial(daysUsed: 40, seller =>
    {
        using var dialog = new LicenseKeyDialog(ProductLicense.Service.WhyBlocked(LicensedAction.CreateOrder)!);
        Open(dialog, "license-trial-over");
        var input = Descendants(dialog).OfType<TextBox>().Single();
        input.Text = "VN1-AAAAA";
        dialog.AcceptButton!.PerformClick();
        Open(dialog, "license-wrong-key");
        Assert.Equal(DialogResult.None, dialog.DialogResult);

        input.Text = new LicenseKey
        {
            ShopName = "Quảng cáo Ánh Dương",
            IssuedOn = new DateOnly(2027, 1, 2),
            Computers = [Computer],
        }.Sign(seller);
        dialog.AcceptButton.PerformClick();
        Assert.Equal(DialogResult.OK, dialog.DialogResult);
        Assert.Equal(LicenseKind.Licensed, ProductLicense.Service.Status.Kind);
    });

    [Fact]
    public void Error_Dialog_Says_What_To_Do() => WindowThread.Run(() =>
    {
        var error = new InvalidOperationException("Không ghi được file don-hang/BG-2701-003.json vì ổ đĩa đầy.");
        using var goesOn = new ErrorDialog(error, @"C:\nhat-ky\loi-20270102.txt", mustClose: false);
        Open(goesOn, "error");
        using var ends = new ErrorDialog(error, null, mustClose: true);
        Open(ends, "error-must-close");
    });

    [Fact]
    public void Notices_Dialog_Opens_Without_The_File() => WindowThread.Run(() =>
    {
        using var dialog = new NoticesDialog();
        Open(dialog, "notices");
        Assert.Contains("AJ Isaacs", NoticesDialog.ReadNotices(@"C:\khong-co\THIRD-PARTY-NOTICES.txt"));
    });

    /// <summary>The original windows name their maker's app in their texts; here they name this one.</summary>
    [Fact]
    public void Texts_Of_The_Original_Windows_Name_This_App()
    {
        Tr.NameProduct("VietnamNest");
        try
        {
            // Texts of no window, so that no translation answers instead.
            Assert.Equal("OldNest, VietnamNest", Tr.S("OldNest, OpenNest"));
            Assert.Equal("Check Api:Keys:OpenNest in VietnamNest.", Tr.S("Check Api:Keys:OpenNest in OpenNest."));
        }
        finally
        {
            Tr.NameProduct("OpenNest");
        }
    }

    private static void WithTrial(int daysUsed, Action<ECDsa> test) => WindowThread.Run(() =>
    {
        var before = ProductLicense.Service;
        using var seller = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var folder = Directory.CreateTempSubdirectory("vietnamnest-license-");
        try
        {
            var publicKey = Convert.ToBase64String(seller.ExportSubjectPublicKeyInfo());
            _ = new LicenseService(folder.FullName, publicKey, new ShiftedClock(-daysUsed), Computer).Status;
            ProductLicense.Service = new LicenseService(folder.FullName, publicKey, null, Computer);
            test(seller);
        }
        finally
        {
            ProductLicense.Service = before;
            folder.Delete(recursive: true);
        }
    });

    private static void Open(Form dialog, string name)
    {
        dialog.Show();
        Stage.Shoot(dialog, $"dialog-{name}");
        LayoutCheck.AssertClean(dialog);
    }

    private static IEnumerable<string> TextsIn(Form dialog) => Descendants(dialog).Select(control => control.Text);

    private static IEnumerable<Control> Descendants(Control root) =>
        root.Controls.Cast<Control>().SelectMany(Descendants).Prepend(root);

    private sealed class ShiftedClock(int days) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow().AddDays(days);
    }
}
