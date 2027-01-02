#nullable enable
using System;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Licensing;

namespace OpenNest.Product.Advanced;

/// <summary>
/// "Xuất cho máy ở xưởng" in the nesting window's file menu: what was laid out by hand leaves as the same
/// files the shop pages write.
/// </summary>
internal static class MachineExportMenu
{
    public const string Title = "Xuất cho máy ở xưởng...";

    /// <param name="after">The item it goes under.</param>
    /// <param name="document">The nest on screen, or null.</param>
    /// <param name="isBusy">True while parts are being laid out.</param>
    public static ToolStripMenuItem AddTo(ToolStripMenuItem menu, ToolStripItem after, Func<EditNestForm?> document,
        Func<bool> isBusy)
    {
        var item = new ToolStripMenuItem(Title) { Name = "mnuFileExportMachine" };
        item.Click += (_, _) => Export(document(), isBusy());
        menu.DropDownItems.Insert(menu.DropDownItems.IndexOf(after) + 1, item);
        menu.DropDownOpening += (_, _) => item.Enabled = document() is not null;
        return item;
    }

    private static void Export(EditNestForm? document, bool isBusy)
    {
        if (document is null)
            return;
        if (isBusy || document.IsFillRunning)
        {
            Ui.Tell(document, "Đang xếp dở. Chờ xếp xong hoặc dừng lại rồi xuất.");
            return;
        }
        if (document.Nest.Plates.All(plate => plate.Parts.Count == 0))
        {
            Ui.Tell(document, "Bản xếp chưa có chi tiết nào. Xếp chi tiết lên tấm trước.");
            return;
        }
        if (!ProductLicense.Allows(document, LicensedAction.ExportMachineFiles))
            return;
        var shown = System.Math.Clamp(document.PlateManager.CurrentIndex, 0, document.Nest.Plates.Count - 1);
        using var dialog = new MachineExportDialog(document.Nest, shown, MachineExportChoice.Load());
        dialog.ShowDialog(document.FindForm());
        dialog.Choice.Save();
    }
}
