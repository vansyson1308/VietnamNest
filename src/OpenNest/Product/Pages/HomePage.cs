#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Storage;

namespace OpenNest.Product.Pages;

/// <summary>Where the day starts: the two jobs, orders on the go, what is due and leftovers worth using.</summary>
internal sealed class HomePage : ShopPage
{
    private readonly BackgroundRead read;
    private readonly Card setup = new() { Visible = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    private readonly TabStrip filter = new();
    private readonly ShopGrid orders = new()
    {
        EmptyText = "Chưa có đơn nào. Bấm Làm biển chữ nổi để báo giá đơn đầu tiên.",
    };
    private readonly ShopGrid due = NewList("Không có đơn nào phải giao trong 7 ngày tới.");
    private readonly ShopGrid offcuts = NewList("Kho chưa có tấm thừa nào còn trống.");

    private IReadOnlyList<(string Name, OrderStatus? Status)> filters = [];
    private HomeNews news = new();

    public HomePage(IShopHost host) : base(host, "Trang chủ")
    {
        read = NewRead();
        BuildOrders();
        due.AddPainted("due", "", 100, PaintDue, fill: 1);
        due.RowActivated += (_, _) => Open((due.SelectedTag as DueOrder)?.Order.Number);
        offcuts.AddPainted("offcut", "", 100, PaintOffcut, fill: 1);
        offcuts.RowActivated += (_, _) => Host.GoTo(PageId.Offcuts);
        setup.Fill = Theme.WarningSoft;
        setup.Border = Color.FromArgb(0xF0, 0xCF, 0xAE);
        Arrange();
    }

    public override void OnShown() =>
        read.Start(() => HomeNews.Read(Session, DateOnly.FromDateTime(DateTime.Today)), Show);

    public override bool HandleShortcut(Keys keys)
    {
        if (keys != (Keys.Control | Keys.N))
            return false;
        Host.StartNew(PageId.Sign);
        return true;
    }

    private static ShopGrid NewList(string emptyText)
    {
        var list = new ShopGrid { ColumnHeadersVisible = false, EmptyText = emptyText };
        list.RowTemplate.Height = 52;
        return list;
    }

    private void Arrange()
    {
        var sign = new TileButton("Làm biển chữ nổi", "Gõ tên biển, ra giá, vật tư, file cắt và dưỡng lắp",
            IconKind.Sign, isPrimary: true);
        sign.Click += (_, _) => Host.StartNew(PageId.Sign);
        var laser = new TileButton("Báo giá cắt laser", "Thả file DXF, SVG, PDF vào, ra giá theo mét cắt",
            IconKind.Laser, isPrimary: false);
        laser.Click += (_, _) => Host.StartNew(PageId.Laser);
        var tiles = Ui.Columns(Theme.Space, [1, 1], sign, laser);
        tiles.Margin = new Padding(0, 0, 0, Theme.Space);

        var all = new LinkButton("Xem hết", IconKind.Right);
        all.Click += (_, _) => Host.GoTo(PageId.Orders);
        var shelf = new LinkButton("Mở kho", IconKind.Right);
        shelf.Click += (_, _) => Host.GoTo(PageId.Offcuts);
        var side = Halves(new SectionCard("Sắp đến hạn giao", due),
            new SectionCard("Tấm thừa đáng dùng", offcuts, shelf));

        var lower = new LayoutGrid { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        lower.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        lower.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        lower.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        lower.Controls.Add(Filled(new SectionCard("Đơn gần đây", OrdersWithFilter(), all),
            new Padding(0, 0, Theme.Space, 0)), 0, 0);
        lower.Controls.Add(side, 1, 0);

        var page = new LayoutGrid { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        setup.Anchor = tiles.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        page.Controls.Add(setup, 0, 0);
        page.Controls.Add(tiles, 0, 1);
        page.Controls.Add(lower, 0, 2);
        Body.Controls.Add(page);
    }

    private static LayoutGrid Halves(Control top, Control bottom)
    {
        var halves = new LayoutGrid { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        halves.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        halves.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        halves.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        halves.Controls.Add(Filled(top, new Padding(0, 0, 0, Theme.Space)), 0, 0);
        halves.Controls.Add(Filled(bottom, new Padding(0)), 0, 1);
        return halves;
    }

    private static Control Filled(Control control, Padding margin)
    {
        control.Dock = DockStyle.Fill;
        control.Margin = margin;
        return control;
    }

    private Panel OrdersWithFilter()
    {
        filter.Picked += (_, _) => FillOrders();
        filter.Dock = DockStyle.Top;
        orders.Dock = DockStyle.Fill;
        var panel = new Panel();
        panel.Controls.Add(orders);
        panel.Controls.Add(filter);
        filter.TabIndex = 0;
        orders.TabIndex = 1;
        return panel;
    }

    private void BuildOrders()
    {
        orders.AddText("number", "Số đơn", 120);
        orders.AddText("customer", "Khách", 110, fill: 10);
        orders.AddText("title", "Nội dung", 110, fill: 12);
        orders.AddText("total", "Tổng tiền", 130, isRight: true);
        orders.AddPainted("status", "Trạng thái", 130, (graphics, box, tag) =>
            StatusChip.Draw(graphics, box, ((OrderSummary)tag!).Status));
        orders.RowActivated += (_, _) => Open((orders.SelectedTag as OrderSummary)?.Number);
    }

    private void Show(HomeNews shown)
    {
        news = shown;
        ShowSetup();
        filters = [("Tất cả", null), .. StatusText.All.Select(status => (StatusText.Of(status), (OrderStatus?)status))
            .Where(item => news.Orders.Any(order => order.Status == item.Item2))];
        filter.SetNames(filters.Select(item => $"{item.Name} {CountOf(item.Status)}"));
        FillOrders();
        Fill(due, news.Due, item => $"{item.Order.Number} {item.Order.CustomerName}");
        Fill(offcuts, news.Offcuts, piece => $"{piece.Offcut.Code} {piece.Material}");
    }

    private int CountOf(OrderStatus? status) =>
        status is null ? news.Orders.Count : news.Orders.Count(order => order.Status == status);

    private void FillOrders()
    {
        var status = filters.ElementAtOrDefault(filter.SelectedIndex).Status;
        orders.Rows.Clear();
        foreach (var order in news.Orders.Where(order => status is null || order.Status == status).Take(30))
        {
            orders.AddRow(order, order.Number, order.CustomerName, order.Title, VietnameseMoney.Format(order.TotalVnd),
                StatusText.Of(order.Status));
        }
        orders.ClearSelection();
    }

    private static void Fill<T>(ShopGrid list, IReadOnlyList<T> items, Func<T, string> textOf) where T : class
    {
        list.Rows.Clear();
        foreach (var item in items)
            list.AddRow(item, textOf(item));
        list.ClearSelection();
    }

    private void ShowSetup()
    {
        var rows = new List<Control>();
        if (news.NeedsProfile)
            rows.Add(SetupRow("Điền tên, địa chỉ và số điện thoại xưởng để in lên báo giá.", "Điền thông tin",
                PageId.Shop));
        if (news.HasSamplePrices)
        {
            rows.Add(SetupRow("Đang dùng giá mẫu. Xem lại và sửa theo giá của xưởng trước khi báo khách.",
                "Xem bảng giá",
                PageId.Prices));
        }
        rows.AddRange(news.Problems.Select(problem => Ui.Text(problem)));
        foreach (Control old in setup.Controls.Cast<Control>().ToList())
            old.Dispose();
        setup.Visible = rows.Count > 0;
        if (rows.Count == 0)
            return;
        var stack = Ui.Stack(Theme.Gap, [.. rows]);
        stack.Dock = DockStyle.Top;
        setup.Controls.Add(stack);
    }

    private Control SetupRow(string text, string action, PageId page)
    {
        var button = new QuietButton(action);
        button.Click += (_, _) => Host.GoTo(page);
        return Ui.Columns(Theme.Space, [1, 0], Ui.Text(text), button);
    }

    private void Open(string? number)
    {
        if (number is not null)
            read.Start(() => Session.Orders.Load(number), Host.OpenOrder);
    }

    private static void PaintDue(Graphics graphics, Rectangle box, object? tag)
    {
        if (tag is not DueOrder due)
            return;
        var day = DueText.Of(due.Order.DueOn!.Value, due.Order.DueOn.Value.AddDays(-due.DaysLeft));
        TwoLines.Draw(graphics, box, Filled(due.Order.CustomerName, due.Order.Number),
            $"{due.Order.Number}  {due.Order.Title}", day, due.DaysLeft <= 1 ? Theme.Warning : Theme.Text);
    }

    private static void PaintOffcut(Graphics graphics, Rectangle box, object? tag)
    {
        if (tag is not ShelfPiece piece)
            return;
        var thumbnail = new Rectangle(box.X, box.Y + 8, 52, box.Height - 16);
        ShapePainter.DrawThumbnail(graphics, piece.Offcut.Shape, thumbnail, Theme.AccentSoft, Theme.Accent);
        var text = new Rectangle(thumbnail.Right + 12, box.Y, box.Right - thumbnail.Right - 12, box.Height);
        TwoLines.Draw(graphics, text, piece.Material, $"{piece.Offcut.Code}  {SizeText.Of(piece.Offcut.Shape)}",
            piece.ValueVnd > 0 ? VietnameseMoney.Format(piece.ValueVnd) : "", Theme.Text);
    }

    private static string Filled(string text, string otherwise) => text.Length > 0 ? text : otherwise;
}
