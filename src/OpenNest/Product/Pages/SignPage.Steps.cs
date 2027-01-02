#nullable enable
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Mockups;
using OpenNest.Product.Pages.Signs.Dialogs;
using OpenNest.Product.Pages.Signs.Model;
using OpenNest.Product.Pages.Signs.Widgets;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Importing;
using VietnamNest.Shop.Licensing;
using VietnamNest.Shop.Mockups;
using VietnamNest.Shop.Orders;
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

    /// <summary>“CÀ PHÊ AN” chưa lưu: how every question about unsaved work begins.</summary>
    private string Unsaved => $"Biển “{desk.Input.Item.Title}” chưa lưu vào đơn hàng.";

    private void PrintQuote() => Print(PrintKind.Quote, path =>
    {
        desk.MarkPrinted();
        Host.Toast($"Đã lưu đơn {desk.Order!.Number} và mở báo giá.", "Mở thư mục",
            () => Launcher.Open(this, Path.GetDirectoryName(path)!));
    });

    private Order Save()
    {
        if (desk.Order is null)
            ProductLicense.Demand(this, LicensedAction.CreateOrder);
        RememberChoices();
        var order = desk.Save();
        autosave.Forget();
        // Work left from before is another sign, and saving this one settles nothing about it.
        if (draftBar.Offered is { } left)
            autosave.PutBack(left);
        _ = customer.RefreshAsync();
        return order;
    }

    private void SaveAndTell() => Host.Toast($"Đã lưu đơn {Save().Number}.");

    private void ExportFiles()
    {
        if (!ProductLicense.Allows(this, LicensedAction.ExportMachineFiles))
            return;
        if (desk.Layout!.Plans.Any(plan => !plan.IsComplete)
            && !Ui.Ask(this, "Còn chi tiết chưa xếp được lên tấm, file cắt sẽ thiếu. Vẫn xuất?", "Vẫn xuất"))
            return;
        var usual = Path.Combine(Session.Folder.Root, "file-cat", desk.Order!.Number);
        var folder = preferences.ExportFolder.Length > 0 ? preferences.ExportFolder : usual;
        using var dialog = new ExportDialog(Session, desk.Layout!, desk.Order.Number, folder,
            offersTicket: false, request =>
                Task.FromResult(desk.Export(request.Machines, request.Folder, request.Overwrite)));
        dialog.ShowDialog(FindForm());
        if (dialog.Folder != usual)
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
        var menu = new ShopMenu();
        var hasSheets = desk.Layout is not null;
        menu.Add("Báo giá cho khách (Ctrl+P)", PrintQuote);
        foreach (var kind in new[] { PrintKind.ProductionTicket, PrintKind.CuttingSheets, PrintKind.DeliveryNote })
            menu.Add(OrderPrints.NameOf(kind), () => Print(kind), hasSheets || kind == PrintKind.DeliveryNote);
        menu.Add("Dưỡng lắp 1:1...", PrintTemplate, desk.Builds.Any(build => build.Artwork.Glyphs.Count > 0));
        menu.Show(prices.PrintButton, 0, -menu.PreferredSize.Height);
    }

    /// <summary>Saves, then writes a paper in the background and opens it.</summary>
    private void Print(PrintKind kind, Action<string>? whenDone = null) => Ui.Try(this, () =>
    {
        var order = Save();
        printing.Start(() => new OrderPrints(Session).Write(kind, order), path =>
        {
            Launcher.Open(this, path);
            whenDone?.Invoke(path);
        });
    });

    private void PrintTemplate() => Ui.Try(this, () =>
    {
        var order = Save();
        using var dialog = new TemplateDialog(desk.Builds.Where(build => build.Artwork.Glyphs.Count > 0).ToList());
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        var (sign, settings) = (dialog.Sign, dialog.Settings);
        printing.Start(() => new OrderPrints(Session).WriteTemplate(order, sign, settings),
            path => Launcher.Open(this, path));
    });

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

    private void TryOnPhoto()
    {
        if (desk.Draft is not { Build: { Artwork.Glyphs.Count: > 0 } build })
            return;
        var customer = desk.Input.Customer;
        using var dialog = new MockupDialog(Session, build, desk.Input.Item.Mockup,
            spec => Session.DraftSign(spec, customer).Build);
        FitToWindow(dialog);
        dialog.ShowDialog(FindForm());
        Keep(dialog.Mockup, dialog.Spec);
    }

    /// <summary>A photo is worth all the room there is.</summary>
    private void FitToWindow(Form dialog)
    {
        if (FindForm() is { } window)
            dialog.Size = new System.Drawing.Size(window.Width - 2 * Theme.Wide, window.Height - 2 * Theme.Wide);
    }

    internal void Keep(SignMockup? mockup, SignSpec spec)
    {
        var item = desk.Input.Item;
        if (mockup == item.Mockup && spec == item.Spec)
            return;
        var isDropped = mockup is null && item.Mockup is not null;
        desk.Edit(input => input.WithItem(input.Item with { Mockup = mockup, Spec = spec }));
        if (isDropped)
            Host.Toast("Đã bỏ ảnh ướm của biển này.", "Hoàn tác", desk.Undo);
    }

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
        var answer = Ui.AskToSave(this, $"{Unsaved} Lưu lại trước?");
        if (answer == DialogResult.OK)
            return Ui.Try(this, () => Save());
        if (answer != DialogResult.No)
            return false;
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
        if (!OfferToSave())
        {
            draftBar.Offer(left);
            return;
        }
        Order? order = null;
        if (left.OrderNumber is { } number)
            Ui.Try(this, () => order = Session.Orders.Load(number));
        desk.Resume(left.Input, order);
        view.Show(SignView.Front);
        Refill();
    }

    private void KeepDraft()
    {
        if (desk.HasUnsavedWork)
            autosave.Keep(desk.Input, desk.Order?.Number, DateTime.Now);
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
        var drawing = await view.Busy.RunAsync($"Đang đọc {Path.GetFileName(path)}...",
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
