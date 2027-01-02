using OpenNest;
using OpenNest.CNC;
using OpenNest.Geometry;
using OpenNest.Product;
using OpenNest.Product.Advanced;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Cutting.Export;
using Size = System.Drawing.Size;

namespace VietnamNest.Shop.UiTests;

public sealed class MachineExportTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"vietnamnest-export-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    internal static Nest NestWithOnePart(int plates = 1)
    {
        var program = new OpenNest.CNC.Program();
        program.Codes.Add(new RapidMove(new Vector(0, 0)));
        foreach (var corner in new Vector[] { new(100, 0), new(100, 60), new(0, 60), new(0, 0) })
            program.Codes.Add(new LinearMove(corner));
        var drawing = new Drawing("Bản mã", program);
        var nest = new Nest { Name = "N27-0012", Units = Units.Millimeters, Thickness = 3, Material = new Material("Thép") };
        for (var i = 0; i < plates; i++)
        {
            var plate = new Plate(1500, 3000);
            plate.Parts.Add(new Part(drawing, new Vector(20 + i, 20)));
            nest.Plates.Add(plate);
        }
        return nest;
    }

    [Fact]
    public void Dialog_Writes_Every_Plate_And_Says_How_To_Open_Them() => WindowThread.Run(() =>
    {
        using var dialog = new MachineExportDialog(NestWithOnePart(12), 0, new MachineExportChoice());
        dialog.Show();
        Stage.Shoot(dialog, "dialog-machine-export-empty");
        LayoutCheck.AssertClean(dialog);
        dialog.Press();
        Assert.Contains(dialog.Shown, notice => notice.Text.Contains("Chọn máy"));
        dialog.Use(MachineFormat.Find("dxf-laser-kim-loai")!, folder, null, everyPlate: true);
        Stage.Shoot(dialog, "dialog-machine-export");
        LayoutCheck.AssertClean(dialog);
        dialog.Press();
        Assert.Equal(12, dialog.Written.Count);
        Assert.Equal("0012T01.dxf", Path.GetFileName(dialog.Written[0].Path));
        Assert.Equal(12, Directory.GetFiles(folder, "*.dxf").Length);
        Stage.Shoot(dialog, "dialog-machine-export-done");
        LayoutCheck.AssertClean(dialog);
        Assert.Equal("dxf-laser-kim-loai", dialog.Choice.FormatId);
    });

    [Fact]
    public void Dialog_Writes_Only_The_Plate_On_Screen_And_Asks_Before_Writing_Over() => WindowThread.Run(() =>
    {
        foreach (var answer in new[] { DialogResult.Cancel, DialogResult.OK })
        {
            using var dialog = new MachineExportDialog(NestWithOnePart(3), 1, new MachineExportChoice());
            dialog.Show();
            dialog.Use(MachineFormat.Find("dxf-laser-mica")!, folder, null, everyPlate: false);
            dialog.Press();
            if (answer == DialogResult.Cancel)
                Assert.Equal("0012T02.dxf", Path.GetFileName(Assert.Single(dialog.Written).Path));
            using var again = new MachineExportDialog(NestWithOnePart(3), 1, dialog.Choice);
            again.Show();
            again.Use(MachineFormat.Find("dxf-laser-mica")!, folder, null, everyPlate: false);
            Ui.Answer = _ => answer;
            again.Press();
            Assert.Equal(answer == DialogResult.OK ? 1 : 0, again.Written.Count);
        }
    });

    [Fact]
    public void Dialog_Refuses_Half_A_Path() => WindowThread.Run(() =>
    {
        using var dialog = new MachineExportDialog(NestWithOnePart(), 0, new MachineExportChoice());
        dialog.Show();
        dialog.Use(MachineFormat.Find("dxf-laser-mica")!, "Cat", null, everyPlate: false);
        dialog.Press();
        Assert.Empty(dialog.Written);
        Assert.Contains(dialog.All().OfType<TextField>(), field => field.Error is not null);
    });

    /// <summary>On a laptop screen with many materials the buttons must stay in reach.</summary>
    [Fact]
    public void A_Long_Dialog_Scrolls_And_Keeps_Its_Buttons() => WindowThread.Run(() =>
    {
        using var dialog = new MessageDialog(string.Join("\n", Enumerable.Repeat("Một dòng dài.", 200)), "Đã hiểu", null);
        dialog.Show();
        WindowThread.Settle();
        var screen = Screen.FromControl(dialog).WorkingArea;
        Assert.True(dialog.Height <= screen.Height, $"{dialog.Height} on {screen.Height}");
        Assert.Equal(new Size(460, dialog.ClientSize.Height), dialog.ClientSize);
    });
}
