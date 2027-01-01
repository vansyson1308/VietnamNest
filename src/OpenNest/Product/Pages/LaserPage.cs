#nullable enable
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Laser;
using VietnamNest.Shop.LaserQuotes;
using VietnamNest.Shop.Orders;

namespace OpenNest.Product.Pages;

/// <summary>From a pile of customer files to a quote, cut files and leftovers on the shelf.</summary>
internal sealed partial class LaserPage : ShopPage
{
    private const int SideWidth = 340;
    private const int RowsTab = 0;
    private const int InspectTab = 1;
    private const int SheetsTab = 2;

    private readonly LaserDesk desk;
    private readonly LaserDraftStore drafts;
    private readonly FileReader reader;
    private readonly BusyBar busy = new();
    private readonly LaserDropZone dropZone = new() { Dock = DockStyle.Fill };
    private readonly LaserTabs tabs = new("Chi tiết", "Soi file", "Tấm cắt");
    private readonly LaserRowsView rowsView;
    private readonly LaserInspectView inspectView;
    private readonly LaserSheetsView sheetsView;
    private readonly LaserSidePanel side;
    private readonly Panel work = new() { Dock = DockStyle.Fill };
    private readonly QuietButton addFiles = new("Thêm file", IconKind.Add);
    private readonly QuietButton paste = new("Dán số lượng từ Excel", IconKind.Copy);
    private readonly QuietButton startNew = new("Báo giá mới", IconKind.Laser);
    private readonly System.Windows.Forms.Timer autosave = new() { Interval = 2000 };
    private bool lookedForDraft;

    public LaserPage(IShopHost host) : base(host, "Báo giá laser")
    {
        desk = new LaserDesk(Session.Prices);
        drafts = new LaserDraftStore(Session.Folder);
        reader = new FileReader(desk, busy);
        rowsView = new LaserRowsView(desk, host) { Dock = DockStyle.Fill };
        inspectView = new LaserInspectView(desk, reader.DrawingOf) { Dock = DockStyle.Fill, Visible = false };
        sheetsView = new LaserSheetsView(desk) { Dock = DockStyle.Fill, Visible = false };
        side = new LaserSidePanel(desk) { Dock = DockStyle.Right, Width = SideWidth };
        Arrange();
        Listen();
        ShowDesk();
    }

    /// <summary>Opens a finished PDF or folder in Windows. Tests put something quieter here.</summary>
    internal Action<string> OpenInWindows { get; set; } = OpenWithShell;

    /// <summary>Holds a folder for each order's papers and cut files.</summary>
    internal string OutputFolder { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "VietnamNest");

    internal LaserDesk Desk => desk;
    internal bool IsBusy => busy.IsBusy;

    public override void OnShown()
    {
        desk.UsePrices(Session.Prices);
        side.SetRushPercent(Session.Prices.RushPercent);
        if (lookedForDraft)
            return;
        lookedForDraft = true;
        ResumeDraft();
    }

    public override void StartNew()
    {
        if (!MayLeaveWork())
            return;
        desk.StartNew();
        ShowTab(RowsTab);
    }

    public override void OpenOrder(Order order)
    {
        // A draft kept from last time must not come back over the order just opened.
        lookedForDraft = true;
        if (!MayLeaveWork())
            return;
        desk.UsePrices(Session.Prices);
        desk.Open(order, order.CutPlans.Count > 0 ? Session.LayoutOf(order) : null);
        ShowTab(RowsTab);
    }

    public override bool CanClose()
    {
        if (busy.IsBusy && !Ui.Ask(this, "Đang chạy dở. Dừng lại và đóng app?", "Dừng và đóng", "Ở lại"))
            return false;
        busy.Stop();
        KeepDraftNow();
        return true;
    }

    public override bool HandleShortcut(Keys keys)
    {
        switch (keys)
        {
            case Keys.Control | Keys.N:
                StartNew();
                return true;
            case Keys.Control | Keys.O:
                ChooseFiles();
                return true;
            case Keys.Control | Keys.S:
                Save();
                return true;
            case Keys.Control | Keys.P:
                SaveAndPrint();
                return true;
            case Keys.F8:
                side.HidesProfit = !side.HidesProfit;
                Host.Toast(side.HidesProfit ? "Đã ẩn lãi. Bấm F8 để hiện lại." : "Đang hiện lãi.");
                return true;
            case Keys.Control | Keys.Z when !IsTyping():
                desk.Undo();
                return true;
            case Keys.Control | Keys.V when !IsTyping():
                PasteFromClipboard();
                return true;
            default:
                return false;
        }
    }

    protected override void OnDragEnter(DragEventArgs e)
    {
        base.OnDragEnter(e);
        var takes = e.Data?.GetDataPresent(DataFormats.FileDrop) == true && !desk.View.IsLocked;
        e.Effect = takes ? DragDropEffects.Copy : DragDropEffects.None;
        dropZone.IsHot = takes;
    }

    protected override void OnDragLeave(EventArgs e)
    {
        base.OnDragLeave(e);
        dropZone.IsHot = false;
    }

    protected override void OnDragDrop(DragEventArgs e)
    {
        base.OnDragDrop(e);
        dropZone.IsHot = false;
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] dropped)
            AddFiles(dropped);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            autosave.Dispose();
            reader.Dispose();
        }
        base.Dispose(disposing);
    }

    private void Arrange()
    {
        Actions.Controls.AddRange([startNew, paste, addFiles]);
        addFiles.Margin = new Padding(0);
        var top = Ui.Columns(Theme.Space, [0, 1], tabs, busy);
        top.Dock = DockStyle.Top;
        top.MinimumSize = new Size(0, 52);
        busy.Height = Theme.FieldHeight + 4;
        work.Controls.Add(rowsView);
        work.Controls.Add(inspectView);
        work.Controls.Add(sheetsView);
        work.Controls.Add(top);
        top.TabIndex = 0;
        Body.Controls.Add(work);
        Body.Controls.Add(new Panel { Dock = DockStyle.Right, Width = Theme.Space });
        Body.Controls.Add(side);
        Body.Controls.Add(dropZone);
        (work.TabIndex, side.TabIndex) = (0, 1);
        AllowDrop = true;
    }

    private void Listen()
    {
        desk.Changed += (_, _) => HandleChange();
        busy.BusyChanged += (_, _) => side.IsBusy = busy.IsBusy;
        reader.DrawingReady += (_, _) => inspectView.ShowDesk();
        autosave.Tick += (_, _) => KeepDraft();

        dropZone.ChooseRequested += (_, _) => ChooseFiles();
        addFiles.Click += (_, _) => ChooseFiles();
        paste.Click += (_, _) => PasteFromClipboard();
        startNew.Click += (_, _) => StartNew();
        tabs.Picked += (_, _) => ShowTab(tabs.SelectedIndex);
        rowsView.InspectRequested += Inspect;
        inspectView.DrawingNeeded += reader.Look;
        sheetsView.LayOutRequested += (_, _) => LayOut();
        side.NextRequested += (_, _) => DoNext();
        side.SaveRequested += (_, _) => Save();
        side.CopyRequested += (_, _) => CopyMessage();
        side.UndoCutRequested += (_, _) => UndoCut();
    }

    private void HandleChange()
    {
        ShowDesk();
        autosave.Stop();
        autosave.Start();
        if (!busy.IsBusy && desk.Draft.Files.Any(file => file.IsReading))
            _ = reader.ReadWaitingAsync();
    }

    private void ShowDesk()
    {
        var hasWork = desk.Draft.Files.Count > 0 || desk.Order is not null;
        dropZone.Visible = !hasWork;
        foreach (Control part in Body.Controls)
            part.Visible = part == dropZone ? !hasWork : hasWork;
        foreach (var button in new Control[] { startNew, paste, addFiles })
            button.Visible = hasWork;
        paste.Enabled = addFiles.Enabled = !desk.View.IsLocked;
        SetHeading(desk.Order is { } order ? $"Báo giá {order.Number}{(desk.View.IsChanged ? " (chưa lưu)" : "")}"
            : Title);
        if (!hasWork)
            return;
        var sheets = desk.Layout?.Plans.Sum(plan => plan.Sheets.Count) ?? 0;
        tabs.Rename(RowsTab, $"Chi tiết ({desk.View.Rows.Count})");
        tabs.Rename(SheetsTab, sheets > 0 ? $"Tấm cắt ({sheets})" : "Tấm cắt");
        side.ShowDesk();
        ShowCurrentTab();
    }

    private void ShowTab(int index)
    {
        tabs.SelectedIndex = index;
        ShowCurrentTab();
        rowsView.Visible = index == RowsTab;
        inspectView.Visible = index == InspectTab;
        sheetsView.Visible = index == SheetsTab;
    }

    /// <summary>Only the view on screen is kept up to date.</summary>
    private void ShowCurrentTab()
    {
        switch (tabs.SelectedIndex)
        {
            case RowsTab:
                rowsView.ShowDesk();
                break;
            case InspectTab:
                inspectView.ShowDesk();
                break;
            default:
                sheetsView.ShowDesk();
                break;
        }
    }

    private void Inspect(string fileId)
    {
        inspectView.Open(fileId);
        ShowTab(InspectTab);
    }

    private bool IsTyping() => FocusedIn(this) is TextBoxBase;

    private static Control? FocusedIn(Control parent)
    {
        var control = parent;
        while (control is ContainerControl { ActiveControl: { } inner })
            control = inner;
        return control;
    }

    /// <summary>True when the work on screen is saved, or the person gives it up.</summary>
    private bool MayLeaveWork()
    {
        if (busy.IsBusy)
        {
            Host.Toast("Đang chạy dở. Chờ xong hoặc bấm Huỷ trước.");
            return false;
        }
        return !desk.View.IsChanged
            || Ui.Ask(this, "Báo giá đang làm chưa lưu. Bỏ đi?", "Bỏ báo giá này", "Ở lại");
    }
}
