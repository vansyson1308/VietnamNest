#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product;

/// <summary>The side bar and the page beside it: everything inside the shop window.</summary>
internal sealed class ShopShell : UserControl, IShopHost
{
    private const int SideWidth = 208;
    private const int NarrowSideWidth = 65;

    /// <summary>Below this the side bar shows icons only and leaves its room to the page.</summary>
    private const int NarrowBelow = 1200;

    private readonly Dictionary<PageId, ShopPage> pages = [];
    private readonly Dictionary<PageId, NavButton> buttons = [];
    private readonly Panel area = new() { Dock = DockStyle.Fill, BackColor = Theme.Page };
    private readonly Toast toast = new();
    private readonly List<NavButton> sideButtons = [];
    private readonly Control brand = Brand();
    private readonly SidePanel side;

    public ShopShell(ShopSession session)
    {
        Session = session;
        AutoScaleMode = AutoScaleMode.None;
        Font = Theme.Body;
        BackColor = Theme.Page;
        Controls.Add(area);
        side = SideBar();
        Controls.Add(side);
        Controls.Add(toast);
    }

    /// <summary>The person asked for the original nesting window.</summary>
    public event EventHandler? AdvancedRequested;

    /// <summary>The person asked for the guide, at this topic.</summary>
    public event Action<string>? HelpRequested;
    public event EventHandler? AboutRequested;

    /// <summary>Raised when another page comes on screen.</summary>
    public event EventHandler? PageChanged;

    public ShopSession Session { get; }

    public PageId? Current { get; private set; }

    /// <summary>What the guide opens at for the page on screen.</summary>
    public string HelpTopic => CurrentPage?.HelpTopic ?? ShopHelp.TopicOf(Current);

    public ShopPage? CurrentPage => Current is { } id ? pages[id] : null;

    public void GoTo(PageId page) => Switch(page);

    public void StartNew(PageId page)
    {
        if (Switch(page))
            pages[page].StartNew();
    }

    public void OpenOrder(Order order)
    {
        var page = order.Laser is not null && order.Signs.Count == 0 ? PageId.Laser : PageId.Sign;
        if (Switch(page))
            pages[page].OpenOrder(order);
    }

    void IShopHost.Toast(string text, string? actionText, Action? onAction) => toast.Show(text, actionText, onAction);

    /// <summary>Asks every page that was opened, on screen or not, whether the window may close.</summary>
    public bool CanClose() => pages.Values.All(page => page.CanClose());

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        FitSideBar();
        if (toast.Visible)
            toast.Place();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (CurrentPage?.HandleShortcut(keyData) == true)
            return true;
        if (keyData == Keys.F1)
        {
            AskForHelp();
            return true;
        }
        if (keyData == Keys.F8)
        {
            Privacy.HidesCosts = !Privacy.HidesCosts;
            return true;
        }
        var number = keyData - (Keys.Control | Keys.D1);
        if (number >= 0 && number < ShopPages.All.Count)
        {
            GoTo(ShopPages.All[number].Id);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void AskForHelp() => HelpRequested?.Invoke(HelpTopic);

    private bool Switch(PageId id)
    {
        if (Current == id)
            return true;
        if (CurrentPage is { } leaving && !leaving.CanLeave())
            return false;
        var page = PageOf(id);
        Current = id;
        page.Visible = true;
        foreach (var other in pages.Values.Where(other => other != page))
            other.Visible = false;
        foreach (var (key, button) in buttons)
            button.IsCurrent = key == id;
        page.OnShown();
        PageChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private ShopPage PageOf(PageId id)
    {
        if (pages.TryGetValue(id, out var known))
            return known;
        var page = ShopPages.Of(id).Create(this);
        pages[id] = page;
        area.Controls.Add(page);
        return page;
    }

    private void FitSideBar()
    {
        var isNarrow = Width > 0 && Width < NarrowBelow;
        if (side is null || isNarrow == side.Width < SideWidth)
            return;
        side.Width = isNarrow ? NarrowSideWidth : SideWidth;
        brand.Visible = !isNarrow;
        foreach (var button in sideButtons)
            button.IsNarrow = isNarrow;
    }

    private SidePanel SideBar()
    {
        var help = LinkButton("Hướng dẫn", IconKind.Help, AskForHelp);
        Ui.Tip(help, "Mở đúng phần nói về trang đang xem (F1)");
        var top = Ui.Stack(4, [brand, .. ShopPages.All.Select(PageButton)]);
        top.Dock = DockStyle.Top;
        var bottom = Ui.Stack(4,
            LinkButton("Xếp tấm nâng cao", IconKind.Advanced, () => AdvancedRequested?.Invoke(this, EventArgs.Empty)),
            help,
            LinkButton("Giới thiệu", IconKind.About, () => AboutRequested?.Invoke(this, EventArgs.Empty)));
        bottom.Dock = DockStyle.Bottom;
        var panel = new SidePanel
        {
            Dock = DockStyle.Left,
            Width = SideWidth,
            BackColor = Theme.Surface,
            Padding = new Padding(12, Theme.Space, 13, Theme.Space),
        };
        panel.Controls.Add(top);
        panel.Controls.Add(bottom);
        return panel;
    }

    private static Control Brand()
    {
        var name = Ui.Text("VietnamNest", Theme.Section, Theme.Accent);
        name.Padding = new Padding(10, 6, 0, 14);
        return name;
    }

    private NavButton PageButton(ShopPageEntry entry)
    {
        var button = LinkButton(entry.Title, entry.Icon, () => GoTo(entry.Id));
        buttons[entry.Id] = button;
        return button;
    }

    private NavButton LinkButton(string text, IconKind icon, Action onClick)
    {
        var button = new NavButton(text, icon);
        button.Click += (_, _) => onClick();
        sideButtons.Add(button);
        return button;
    }

    /// <summary>White, with a thin line at the right.</summary>
    private sealed class SidePanel : Panel
    {
        public SidePanel() => DoubleBuffered = true;

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawLine(pen, Width - 1, 0, Width - 1, Height);
        }
    }
}
