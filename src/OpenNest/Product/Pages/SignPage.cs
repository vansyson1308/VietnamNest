#nullable enable
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Model;
using OpenNest.Product.Pages.Signs.Widgets;
using VietnamNest.Shop.Importing;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages;

/// <summary>
/// Raised letters from a typed name to cut files: what it says at the left, how it looks in the middle,
/// what it costs and the next step at the right.
/// </summary>
internal sealed partial class SignPage : ShopPage
{
    private const int WideFrom = 1400;

    private readonly SignDesk desk;
    private readonly FontShelf shelf;
    private readonly SignAutosave autosave;
    private readonly Label heading = Ui.Text("Đơn mới", Theme.Section);
    private readonly CustomerBar customer;
    private readonly IconButton undo = new(IconKind.Undo, "Hoàn tác (Ctrl+Z)");
    private readonly SignTabs tabs = new();
    private readonly InputPanel inputs;
    private readonly ViewPanel view;
    private readonly PricePanel prices;
    private readonly Panel leftFrame;
    private readonly Panel rightFrame;
    private readonly DraftBar draftBar = new();
    private readonly System.Windows.Forms.Timer autosaveTimer = new();
    private SignPreferences preferences;
    private bool wasShown;

    public SignPage(IShopHost host) : base(host, "Làm biển")
    {
        preferences = SignPreferences.Load(Session.Folder);
        desk = new SignDesk(Session);
        shelf = new FontShelf(Session.Fonts) { OnlyVietnamese = preferences.OnlyVietnameseFonts };
        autosave = new SignAutosave(Session.Folder);
        Papers = new Papers(Session);
        desk.Start(SignStart.Empty(preferences, null, Session.Prices));
        customer = new CustomerBar(desk, new CustomerBook(Session.Orders));
        inputs = new InputPanel(desk, Session, shelf) { Dock = DockStyle.Fill };
        view = new ViewPanel(desk, Session) { Dock = DockStyle.Fill };
        prices = new PricePanel(desk, Session) { Dock = DockStyle.Fill };
        leftFrame = Frame(inputs, DockStyle.Left);
        rightFrame = Frame(prices, DockStyle.Right);
        Header.Visible = false;
        Body.Padding = new Padding(Theme.Space, 12, Theme.Space, 12);
        Arrange();
        Listen();
        SetHidden(preferences.HidesCost);
        Refill();
    }

    /// <summary>For tests, which must not open a PDF reader.</summary>
    internal Papers Papers { get; set; }

    internal SignDesk Desk => desk;
    internal InputPanel Inputs => inputs;
    internal ViewPanel Middle => view;
    internal PricePanel Prices => prices;
    internal CustomerBar CustomerFields => customer;

    /// <summary>Ends when the fonts of this computer are listed and the page has one to start with.</summary>
    internal Task FontsReady { get; private set; } = Task.CompletedTask;

    public override void OnShown()
    {
        _ = customer.RefreshAsync();
        desk.Refresh();
        Refill();
        if (wasShown)
            return;
        wasShown = true;
        FontsReady = ReadFontsAsync();
        if (autosave.Find() is { } left && !desk.HasContent)
            draftBar.Offer(left);
        autosaveTimer.Start();
        inputs.FocusText();
    }

    public override bool CanClose()
    {
        if (desk.IsLayingOut && !Ui.Ask(this, "Đang xếp tấm. Dừng lại và thoát?", "Thoát", "Ở lại"))
            return false;
        if (!desk.HasUnsavedWork)
            return true;
        // Whatever the answer, the work is there next time.
        KeepDraft();
        var question = $"Biển “{desk.Input.Item.Title}” chưa lưu vào đơn hàng. Lưu rồi thoát?";
        return desk.Step == SignStep.Type || !Ui.Ask(this, question, "Lưu", "Không lưu")
            || Ui.Try(this, () => Save());
    }

    public override void StartNew()
    {
        if (!OfferToSave())
            return;
        StartEmpty();
    }

    public override void OpenOrder(Order order)
    {
        if (desk.Order?.Number == order.Number && !desk.HasUnsavedWork && desk.Order.ChangedAt == order.ChangedAt)
            return;
        if (!OfferToSave())
            return;
        view.Busy.Stop();
        desk.Open(order);
        view.Show(SignView.Front);
        Refill();
    }

    public override bool HandleShortcut(Keys keys)
    {
        switch (keys)
        {
            case Keys.Control | Keys.N:
                StartNew();
                return true;
            case Keys.Control | Keys.S:
                if (prices.SaveButton.Enabled)
                    prices.SaveButton.PerformClick();
                return true;
            case Keys.Control | Keys.P:
                if (prices.PrintButton.Enabled)
                    PrintQuote();
                return true;
            case Keys.Control | Keys.Z:
                desk.Undo();
                return true;
            case Keys.Control | Keys.Y:
                desk.Redo();
                return true;
            case Keys.F8:
                SetHidden(!prices.HidesCost);
                Refill();
                return true;
            default:
                return false;
        }
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (leftFrame is null)
            return;
        var isWide = Width >= WideFrom;
        leftFrame.Width = (isWide ? 372 : 314) + Theme.Gap;
        rightFrame.Width = (isWide ? 364 : 302) + Theme.Gap;
    }

    protected override void OnDragEnter(DragEventArgs e)
    {
        base.OnDragEnter(e);
        e.Effect = DrawingIn(e) is null ? DragDropEffects.None : DragDropEffects.Copy;
    }

    protected override void OnDragDrop(DragEventArgs e)
    {
        base.OnDragDrop(e);
        if (DrawingIn(e) is { } path)
            ImportDrawing(path);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            autosaveTimer.Dispose();
        base.Dispose(disposing);
    }

    private static string? DrawingIn(DragEventArgs e) =>
        (e.Data?.GetData(DataFormats.FileDrop) as string[])?.FirstOrDefault(path =>
            DrawingImporter.Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase));

    private static Panel Frame(Control content, DockStyle dock)
    {
        var card = new Card { Dock = DockStyle.Fill, Padding = new Padding(1), Margin = new Padding(0) };
        card.Controls.Add(content);
        var frame = new Panel
        {
            Dock = dock,
            Padding = dock == DockStyle.Left ? new Padding(0, 0, Theme.Gap, 0) : new Padding(Theme.Gap, 0, 0, 0),
        };
        frame.Controls.Add(card);
        return frame;
    }

    private void Arrange()
    {
        var startNew = new LinkButton("Đơn mới", IconKind.Add) { Margin = new Padding(0) };
        startNew.Click += (_, _) => StartNew();
        undo.Margin = new Padding(0);
        undo.Click += (_, _) => desk.Undo();
        heading.Anchor = AnchorStyles.Left;
        var top = Ui.Columns(Theme.Gap, [1, 0, 0, 0], heading, customer, undo, startNew);
        top.Dock = DockStyle.Top;
        top.Padding = new Padding(0, 0, 0, Theme.Gap);

        var add = new LinkButton("Thêm biển", IconKind.Add) { Margin = new Padding(0) };
        add.Click += (_, _) => AddSign();
        var copy = new LinkButton("Nhân đôi", IconKind.Copy) { Margin = new Padding(0) };
        copy.Click += (_, _) => desk.Edit(input => input.Duplicate());
        var tabRow = Ui.Columns(Theme.Gap, [1, 0, 0], tabs, add, copy);
        tabRow.Dock = DockStyle.Top;
        tabRow.Padding = new Padding(0, 0, 0, Theme.Gap);

        Body.Controls.Add(view);
        Body.Controls.Add(leftFrame);
        Body.Controls.Add(rightFrame);
        Body.Controls.Add(tabRow);
        Body.Controls.Add(draftBar);
        Body.Controls.Add(top);
        Control[] order = [top, draftBar, tabRow, leftFrame, view, rightFrame];
        for (var i = 0; i < order.Length; i++)
            order[i].TabIndex = i;
        AllowDrop = true;
    }

    private void Listen()
    {
        desk.Changed += Refill;
        tabs.Picked += desk.Show;
        tabs.CloseClicked += index => desk.Edit(input => input.Remove(index));
        inputs.ImportClicked += (_, _) => ChooseDrawing();
        view.LayOutClicked += (_, _) => LayOut();
        prices.HideClicked += (_, _) => HandleShortcut(Keys.F8);
        prices.StepButton.Click += (_, _) => RunStep();
        prices.SaveButton.Click += (_, _) => Ui.Try(this, SaveAndTell);
        prices.PrintButton.Click += (_, _) => ShowPrintMenu();
        prices.MessageButton.Click += (_, _) => CopyMessage();
        draftBar.Resumed += Resume;
        draftBar.Dropped += autosave.Forget;
        autosaveTimer.Interval = (int)SignAutosave.Interval.TotalMilliseconds;
        autosaveTimer.Tick += (_, _) => KeepDraft();
    }

    /// <summary>Shows the desk as it is now, in every part of the page.</summary>
    private void Refill()
    {
        if (IsDisposed)
            return;
        StopUselessLayout();
        heading.Text = desk.Order is { } order ? $"{order.Number}{StatusOf(order)}" : "Đơn mới";
        undo.Enabled = desk.CanUndo;
        customer.ShowItem();
        tabs.Show(desk.Input.Items.Select(item => item.Title).ToList(), desk.Input.Current);
        inputs.ShowItem();
        view.ShowItem();
        prices.ShowItem();
    }

    private static string StatusOf(Order order) => order.Status switch
    {
        OrderStatus.Accepted => ", đã chốt",
        OrderStatus.InProduction => ", đang làm",
        OrderStatus.Cut => ", đã cắt",
        OrderStatus.Delivered => ", đã giao",
        OrderStatus.Cancelled => ", đã huỷ",
        _ => "",
    };

    private void SetHidden(bool hides)
    {
        prices.HidesCost = view.HidesTrouble = hides;
        prices.HideButton.Text = hides ? "Hiện giá vốn (F8)" : "Ẩn giá vốn (F8)";
        Remember(preferences with { HidesCost = hides });
    }

    private async Task ReadFontsAsync()
    {
        var fonts = await shelf.RefreshAsync();
        var font = FontCatalog.StillThere(fonts, preferences.Font) ?? FontCatalog.Default(fonts);
        if (font is not null && !IsDisposed)
            desk.FillInFont(font);
    }

    private FontChoice? UsualFont() =>
        FontCatalog.StillThere(shelf.Listed, preferences.Font) ?? FontCatalog.Default(shelf.Listed);

    private void Remember(SignPreferences next)
    {
        if (next == preferences)
            return;
        preferences = next;
        preferences.Save(Session.Folder);
    }
}
