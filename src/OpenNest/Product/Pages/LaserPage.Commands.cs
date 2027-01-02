#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Laser;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Cutting.Export;
using VietnamNest.Shop.Documents;
using VietnamNest.Shop.Importing;
using VietnamNest.Shop.LaserQuotes;
using VietnamNest.Shop.Licensing;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Storage;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product.Pages;

/// <summary>What the buttons do.</summary>
internal sealed partial class LaserPage
{
    private bool isDraftKept;
    private Task saving = Task.CompletedTask;

    /// <summary>Takes files and folders, dropped or chosen.</summary>
    internal async void AddFiles(IReadOnlyList<string> dropped)
    {
        if (desk.View.IsLocked)
            return;
        var paths = await Task.Run(() => LaserIntake.FilesIn(dropped));
        if (paths.Count == 0)
            Host.Toast("Trong thư mục không có file DXF, DWG, SVG, PDF hay AI.");
        else if (desk.AddFiles(paths) is var added && added < paths.Count)
        {
            Host.Toast(added == 0
                ? "Các file này đã có trong bảng."
                : $"Thêm {added} file, {paths.Count - added} file đã có sẵn.");
        }
    }

    /// <summary>Not awaited by anyone, and a fault in it must still reach the window.</summary>
    private async void ReadFiles() => await reader.ReadWaitingAsync();

    internal void LayOut() => Run(async () =>
    {
        var job = desk.Draft.ToJob();
        var options = new LayoutOptions
        {
            OrderNumber = desk.Order?.Number,
            SheetSizes = desk.Draft.SheetSizes.ToDictionary(pair => pair.Key,
                pair => (pair.Value.WidthMm, pair.Value.LengthMm)),
        };
        var layout = await busy.RunAsync("Đang xếp tấm…", (progress, cancel) => Session.LayOutAsync([], job,
            desk.Draft.Customer, options, new NestNotes(progress), cancel));
        if (layout is null)
            return;
        if (desk.UseLayout(layout, job.Items))
            ShowTab(SheetsTab);
        else
            Host.Toast("Chi tiết vừa thay đổi. Bấm Xếp tấm lần nữa.");
    });

    internal void SaveAndPrint() => Run(async () =>
    {
        if (!SaveOrder())
            return;
        var order = desk.Order!;
        var path = await Task.Run(() => new OrderPrints(Session).Write(PrintKind.Quote, order));
        Host.Toast($"Đã lưu {order.Number}.", "Chép tin nhắn", CopyMessage);
        Launcher.Open(this, path);
    });

    internal void Save()
    {
        if (SaveOrder())
            Host.Toast($"Đã lưu {desk.Order!.Number}.");
    }

    internal void ExportTo(string folder, IReadOnlyList<MachineChoice> machines, bool withTicket) => Run(async () =>
    {
        var layout = desk.Layout!;
        var order = desk.Order!;
        var result = await Task.Run(() => Session.ExportCutting(layout, machines, folder, overwrite: false));
        if (result.ExistingFiles.Count > 0)
        {
            if (!Ui.Ask(this, string.Join("\n", result.Notices.Select(notice => notice.Text)), "Ghi đè"))
                return;
            result = await Task.Run(() => Session.ExportCutting(layout, machines, folder, overwrite: true));
        }
        if (!result.Succeeded)
        {
            Ui.Tell(this, string.Join("\n", result.Notices.Select(notice => notice.Text)));
            return;
        }
        if (withTicket)
        {
            await Task.Run(() => ShopDocuments.WriteCuttingSheets(order, layout.Plans, Session.Prices,
                Path.Combine(folder, $"Phieu cat {order.Number}.pdf")));
        }
        LaserOrders.Save(Session, desk, OrderStatus.InProduction);
        ShowExported(result, folder);
    });

    /// <summary>Shows what was written. Tests, which have nobody to close a dialog, replace it.</summary>
    internal Action<ExportResult, string>? ExportShown { get; set; }

    private void DoNext()
    {
        switch (desk.View.Next)
        {
            case LaserStep.AddFiles:
                ChooseFiles();
                break;
            case LaserStep.ChooseMaterials:
                ShowTab(RowsTab);
                rowsView.SelectUnfinished();
                break;
            case LaserStep.ConfirmGuesses:
                desk.ConfirmGuesses();
                break;
            case LaserStep.LayOut:
                LayOut();
                break;
            case LaserStep.SaveQuote:
                SaveAndPrint();
                break;
            case LaserStep.ExportCutting:
                Export();
                break;
            case LaserStep.MarkCut:
                MarkCut();
                break;
            default:
                StartNew();
                break;
        }
    }

    private void ChooseFiles()
    {
        if (desk.View.IsLocked)
            return;
        var patterns = string.Join(";", DrawingImporter.Extensions.Select(extension => $"*{extension}"));
        using var dialog = new OpenFileDialog
        {
            Title = "Chọn file khách gửi",
            Multiselect = true,
            Filter = $"Bản vẽ ({patterns})|{patterns}|Tất cả|*.*",
        };
        if (dialog.ShowDialog(FindForm()) == DialogResult.OK)
            AddFiles(dialog.FileNames);
    }

    /// <summary>Files copied in Explorer or Zalo are added; anything else is read as names and quantities.</summary>
    private void PasteFromClipboard()
    {
        try
        {
            if (Clipboard.ContainsFileDropList())
                AddFiles([.. Clipboard.GetFileDropList().Cast<string>()]);
            else
                PasteQuantities(Clipboard.ContainsText() ? Clipboard.GetText() : "");
        }
        catch (ExternalException)
        {
            Ui.Tell(this, "Chưa dán được vì chương trình khác đang giữ bộ nhớ tạm. Thử lại sau vài giây.");
        }
    }

    internal void PasteQuantities(string text)
    {
        var result = desk.PasteQuantities(text);
        if (result.Filled > 0 && result.NotFound.Count + result.Unclear.Count == 0)
            Host.Toast(result.Text, "Hoàn tác", desk.Undo);
        else
            Ui.Tell(this, result.Text);
    }

    private bool SaveOrder()
    {
        if (!desk.View.CanSave)
        {
            Host.Toast(desk.View.IsLocked ? "Đơn đã cắt, không sửa được nữa." : desk.View.NextHint);
            return false;
        }
        if (!desk.View.IsChanged)
            return true;
        return (desk.Order is not null || ProductLicense.Allows(this, LicensedAction.CreateOrder))
            && Ui.Try(this, () => LaserOrders.Save(Session, desk));
    }

    private void Export()
    {
        if (!ProductLicense.Allows(this, LicensedAction.ExportMachineFiles))
            return;
        var order = desk.Order!;
        using var dialog = new ExportDialog(Session, desk.Layout!, order.Number, FolderOf(order));
        if (dialog.ShowDialog(FindForm()) == DialogResult.OK)
            ExportTo(dialog.Folder, dialog.Machines, dialog.WithTicket);
    }

    private void ShowExported(ExportResult result, string folder)
    {
        if (ExportShown is { } shown)
        {
            shown(result, folder);
            return;
        }
        using var dialog = new ExportedDialog(result, folder);
        dialog.ShowDialog(FindForm());
    }

    private void MarkCut()
    {
        var kept = desk.KeptOffcuts;
        var question = kept.Count > 0
            ? $"Đã cắt xong cả đơn? App sẽ nhập {kept.Count} tấm thừa vào kho."
            : "Đã cắt xong cả đơn?";
        if (Ui.Ask(this, question, "Đã cắt xong", "Chưa"))
            FinishCut();
    }

    internal void FinishCut()
    {
        if (!Ui.Try(this, () => desk.Saved(Session.MarkCut(desk.ToOrder(), desk.Layout!, desk.KeptOffcuts))))
            return;
        var number = desk.Order!.Number;
        Host.Toast($"Đơn {number} đã cắt xong.", "Hoàn tác", () =>
        {
            // Another order may be on screen by then.
            if (desk.Order?.Number == number)
                UndoCut();
        });
    }

    private void UndoCut()
    {
        if (desk.Order is { Status: OrderStatus.Cut } order
            && Ui.Try(this, () => desk.Saved(Session.UndoCut(order))))
            Host.Toast("Đã lấy lại. Tấm thừa của đơn này đã ra khỏi kho.");
    }

    private void CopyMessage()
    {
        try
        {
            Clipboard.SetDataObject(MessageText(), true, 5, 100);
            Host.Toast("Đã chép. Mở Zalo rồi bấm Ctrl+V.");
        }
        catch (ExternalException)
        {
            Ui.Tell(this, "Chưa chép được vì chương trình khác đang giữ bộ nhớ tạm. Thử lại sau vài giây.");
        }
    }

    internal string MessageText() => QuoteMessage.For(desk.ToOrder(), Session.Profiles.Load().Value);

    /// <summary>Brings back what was being typed when the app closed.</summary>
    private async void ResumeDraft()
    {
        var found = await Task.Run(() =>
        {
            var draft = drafts.Load();
            return (Draft: draft, Order: draft?.OrderNumber is { } number ? LoadOrder(number) : null);
        });
        // Something was opened or dropped in the meantime, or the order it belonged to is gone.
        if (IsDisposed || found.Draft is not { } draft || !desk.Draft.IsEmpty || desk.Order is not null)
            return;
        isDraftKept = true;
        desk.Resume(found.Order is null ? draft with { OrderNumber = null } : draft, found.Order);
        Host.Toast("Đã mở lại báo giá đang làm dở.", "Bỏ, làm mới", () =>
        {
            desk.StartNew();
            KeepDraft();
        });
    }

    private Order? LoadOrder(string number)
    {
        try
        {
            return Session.Orders.Load(number);
        }
        catch (ShopDataException)
        {
            return null;
        }
    }

    /// <summary>Writes the draft away from the window: two hundred drawings take a moment.</summary>
    private void KeepDraft()
    {
        autosave.Stop();
        if (saving.IsCompleted)
            saving = Task.Run(DraftWriter());
        else
            autosave.Start();
    }

    /// <summary>Waits for the last copy to be on disk, for when the app closes.</summary>
    private void KeepDraftNow()
    {
        autosave.Stop();
        saving.Wait();
        DraftWriter()();
    }

    private Action DraftWriter()
    {
        var draft = desk.View.IsChanged ? desk.Draft : new LaserDraft();
        // Nothing new to keep, and nothing kept before: leave the disk alone.
        if (draft.IsEmpty && !isDraftKept)
            return () => { };
        isDraftKept = !draft.IsEmpty;
        return () =>
        {
            try
            {
                drafts.Save(draft);
            }
            catch (ShopDataException)
            {
                // The draft is a spare copy; saving the order itself reports a disk that refuses.
            }
        };
    }

    private async void Run(Func<Task> work)
    {
        if (busy.IsBusy)
            return;
        try
        {
            await work();
        }
        catch (Exception error) when (error is ShopDataException or IOException or UnauthorizedAccessException)
        {
            Ui.Tell(this, error.Message);
        }
    }

    /// <summary>Where cut files go until the person picks another place, such as a USB stick.</summary>
    private static string FolderOf(Order order) => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "VietnamNest", order.Number);

    /// <summary>Hands the nester's notes on as the busy bar shows them.</summary>
    private sealed class NestNotes(IProgress<BusyNote> progress) : IProgress<NestProgressNote>
    {
        public void Report(NestProgressNote note) => progress.Report(new BusyNote(note.Text));
    }
}
