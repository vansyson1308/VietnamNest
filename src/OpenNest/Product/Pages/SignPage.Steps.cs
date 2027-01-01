#nullable enable
using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Dialogs;
using OpenNest.Product.Pages.Signs.Model;
using OpenNest.Product.Pages.Signs.Widgets;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Importing;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Storage;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product.Pages;

/// <summary>What the buttons do.</summary>
internal sealed partial class SignPage
{
    private SignInput? laidOutInput;

    /// <summary>Ends when the sheets that are being laid out are done or stopped.</summary>
    internal Task LayingOut { get; private set; } = Task.CompletedTask;

    internal void RunStep()
    {
        switch (desk.Step)
        {
            case SignStep.LayOut:
                LayOut();
                break;
            case SignStep.SaveAndPrint:
                PrintQuote();
                break;
            case SignStep.Export:
                ExportFiles();
                break;
            case SignStep.MarkCut:
                MarkCut();
                break;
            case SignStep.StartNew:
                StartNew();
                break;
        }
    }

    private void LayOut()
    {
        if (!desk.IsLayingOut)
            LayingOut = LayOutAsync();
    }

    private async Task LayOutAsync()
    {
        try
        {
            RememberChoices();
            view.Show(SignView.Sheets);
            desk.DropEmptySigns();
            laidOutInput = desk.Input;
            await desk.LayOutAsync(inputs.LayoutOptions, RunWithBar);
            if (!IsDisposed && desk.Layout is not null)
                view.Show(SignView.Sheets);
        }
        catch (ShopDataException error)
        {
            Ui.Tell(this, error.Message);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Trace.TraceError(error.ToString());
            Ui.Tell(this, "Không xếp được các chi tiết này. Thử đổi font hoặc cỡ chữ rồi xếp lại.");
        }
        finally
        {
            laidOutInput = null;
        }
    }

    private Task<JobLayout?> RunWithBar(LayoutWork work) => view.Busy.RunAsync("Đang xếp các chi tiết lên tấm...",
        (notes, cancel) => work(new NoteBridge(notes), cancel));

    /// <summary>Stops the search when a sign was changed under it: its result would fit nothing.</summary>
    private void StopUselessLayout()
    {
        if (desk.IsLayingOut && laidOutInput is { } input && !input.Specs.SequenceEqual(desk.Input.Specs))
        {
            laidOutInput = null;
            view.Busy.Stop();
        }
    }

    private void PrintQuote() => Ui.Try(this, () =>
    {
        Save();
        var path = Papers.Quote(desk);
        desk.MarkPrinted();
        Host.Toast($"Đã lưu đơn {desk.Order!.Number} và mở báo giá.", "Mở thư mục",
            () => Papers.Open(System.IO.Path.GetDirectoryName(path)!));
    });

    private Order Save()
    {
        RememberChoices();
        var order = desk.Save();
        autosave.Forget();
        draftBar.Visible = false;
        _ = customer.RefreshAsync();
        return order;
    }

    private void SaveAndTell() => Host.Toast($"Đã lưu đơn {Save().Number}.");

    private void ExportFiles()
    {
        if (desk.Layout!.Plans.Any(plan => !plan.IsComplete)
            && !Ui.Ask(this, "Còn chi tiết chưa xếp được lên tấm, file cắt sẽ thiếu. Vẫn xuất?", "Vẫn xuất"))
            return;
        var folder = preferences.ExportFolder.Length > 0 ? preferences.ExportFolder : Papers.FolderOf(desk.Order!);
        using var dialog = new ExportDialog(desk, Session, folder);
        dialog.ShowDialog(FindForm());
        if (dialog.Folder != Papers.FolderOf(desk.Order!))
            Remember(preferences with { ExportFolder = dialog.Folder });
    }

    private void MarkCut()
    {
        using var dialog = new CutDoneDialog(desk.Layout!.Offcuts, Session.Prices);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        var kept = dialog.Kept;
        if (!Ui.Try(this, () => desk.MarkCut(kept)))
            return;
        var number = desk.Order!.Number;
        var shelved = kept.Count > 0 ? $", cất {kept.Count} tấm thừa vào kho" : "";
        Host.Toast($"Đơn {number} đã cắt{shelved}.", "Hoàn tác", () =>
        {
            if (desk.Order?.Number == number)
                Ui.Try(this, desk.UndoCut);
        });
    }

    private void ShowPrintMenu()
    {
        var menu = new ContextMenuStrip { Font = Theme.Body, ShowImageMargin = false };
        var hasSheets = desk.Layout is not null;
        Add("Báo giá cho khách (Ctrl+P)", true, PrintQuote);
        Add("Phiếu sản xuất cho thợ", hasSheets, () => Print(() => Papers.Ticket(desk)));
        Add("Phiếu cắt từng tấm", hasSheets, () => Print(() => Papers.CuttingSheets(desk)));
        Add("Phiếu giao hàng", true, () => Print(() => Papers.DeliveryNote(desk)));
        Add("Dưỡng lắp 1:1 của biển này...", desk.Draft is { Build.Artwork.Glyphs.Count: > 0 }, PrintTemplate);
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        menu.Show(prices.PrintButton, 0, -menu.PreferredSize.Height);

        void Add(string text, bool isOn, Action run) =>
            menu.Items.Add(new ToolStripMenuItem(text, null, (_, _) => run())
            {
                Enabled = isOn,
                Padding = new Padding(0, 5, 0, 5),
                ToolTipText = isOn ? "" : "Xếp tấm trước đã",
            });
    }

    private void Print(Func<string> write) => Ui.Try(this, () =>
    {
        Save();
        write();
    });

    private void PrintTemplate()
    {
        var sign = desk.Draft!.Build;
        using var dialog = new TemplateDialog(sign);
        if (dialog.ShowDialog(FindForm()) == DialogResult.OK)
            Print(() => Papers.InstallTemplate(desk, sign, dialog.Settings));
    }

    private void CopyMessage() => Ui.Try(this, () =>
    {
        var order = Save();
        try
        {
            Clipboard.SetText(QuoteMessage.For(order, Session.Profiles.Load().Value));
            Host.Toast("Đã chép tin báo giá, dán vào Zalo để gửi khách.");
        }
        catch (ExternalException)
        {
            Ui.Tell(this, "Chưa chép được vì chương trình khác đang giữ bộ nhớ chép. Bấm lại lần nữa.");
        }
    });

    private void AddSign()
    {
        RememberChoices();
        desk.Edit(input => input.Add(SignStart.NewItem(preferences, UsualFont(), Session.Prices)));
        inputs.FocusText();
    }

    private void StartEmpty()
    {
        view.Busy.Stop();
        desk.Start(SignStart.Empty(preferences, UsualFont(), Session.Prices));
        view.Show(SignView.Front);
        Refill();
        inputs.FocusText();
    }

    /// <summary>Before the work on screen goes away. Without saving it can still be brought back.</summary>
    private bool OfferToSave()
    {
        if (!desk.HasUnsavedWork || desk.Step == SignStep.Type)
            return true;
        var (input, order) = (desk.Input, desk.Order);
        if (Ui.Ask(this, $"Biển “{input.Item.Title}” chưa lưu. Lưu lại trước?", "Lưu", "Không lưu"))
            return Ui.Try(this, () => Save());
        autosave.Forget();
        Host.Toast("Đã bỏ biển chưa lưu.", "Lấy lại", () =>
        {
            desk.Resume(input, order);
            Refill();
        });
        return true;
    }

    private void Resume(UnsavedSigns left)
    {
        Order? order = null;
        if (left.OrderNumber is { } number)
            Ui.Try(this, () => order = Session.Orders.Load(number));
        desk.Resume(left.Input, order);
        view.Show(SignView.Front);
        Refill();
    }

    private void KeepDraft()
    {
        if (!desk.HasUnsavedWork)
            return;
        if (autosave.Keep(desk.Input, desk.Order?.Number, DateTime.Now))
            draftBar.Visible = false;
    }

    private void RememberChoices()
    {
        var item = desk.Input.Item;
        var line = item.Spec.Lines.FirstOrDefault();
        Remember(preferences with
        {
            Font = line?.Font ?? preferences.Font,
            CapHeightMm = line?.CapHeightMm ?? preferences.CapHeightMm,
            ConstructionId = item.Spec.Construction.Id,
            Method = item.Method is PriceMethod.Own or null ? preferences.Method : item.Method,
            OnlyVietnameseFonts = shelf.OnlyVietnamese,
        });
    }

    private void ChooseDrawing()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Chọn file hình hoặc logo",
            Filter = $"File hình|{string.Join(";", DrawingImporter.Extensions.Select(extension => $"*{extension}"))}",
        };
        if (dialog.ShowDialog(FindForm()) == DialogResult.OK)
            ImportDrawing(dialog.FileName);
    }

    private async void ImportDrawing(string path)
    {
        if (view.Busy.IsBusy)
            return;
        var drawing = await view.Busy.RunAsync($"Đang đọc {System.IO.Path.GetFileName(path)}...",
            (_, cancel) => Task.FromResult(DrawingImporter.Import(path, cancel: cancel)));
        if (drawing is null || IsDisposed)
            return;
        if (drawing.Failed || drawing.Pieces.Count == 0)
        {
            Ui.Tell(this, drawing.Notices.Select(notice => notice.Text).FirstOrDefault()
                ?? "File này không có hình khép kín nào để cắt.");
            return;
        }
        using var dialog = new ArtworkDialog(drawing);
        if (dialog.ShowDialog(FindForm()) == DialogResult.OK)
            Use(dialog.Chosen);
    }

    /// <summary>Puts a drawing in the empty sign on screen, in place of its old drawing, or on a new tab.</summary>
    internal void Use(ArtworkFile artwork) => desk.Edit(input =>
    {
        var spec = input.Item.Spec;
        var isFree = spec.Artwork is not null || spec.Lines.All(line => string.IsNullOrWhiteSpace(line.Text));
        var target = isFree ? input
            : input.Add(SignStart.NewItem(preferences, UsualFont(), Session.Prices));
        return target.WithSpec(free => free with { Artwork = artwork });
    });

    private sealed class NoteBridge(IProgress<BusyNote> notes) : IProgress<NestProgressNote>
    {
        public void Report(NestProgressNote value) => notes.Report(new BusyNote(value.Text));
    }
}
