#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Licensing;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Storage;

namespace OpenNest.Product.Pages;

/// <summary>Every order: find one, see what it is worth, move it along, print its papers again.</summary>
internal sealed class OrdersPage : ShopPage
{
    private const int DetailWidth = 372;
    private const int NarrowDetailWidth = 316;
    private const int WaitWhileTyping = 250;

    /// <summary>More rows than anyone scrolls through; filling thousands would hold the window up.</summary>
    private const int MostShown = 300;

    private readonly OrderDesk desk;
    private readonly BackgroundRead listRead;
    private readonly BackgroundRead orderRead;
    private readonly BackgroundRead pictureRead;
    private readonly BackgroundRead work;
    private readonly BackgroundRead printing;
    private readonly TextField search = new("Tìm số đơn, tên khách, điện thoại, tên biển") { Icon = IconKind.Search };
    private readonly ChoiceBox status = new() { Width = 180 };
    private readonly QuietButton bin = new("Đơn đã xoá", IconKind.Trash);
    private readonly ShopGrid list = new();
    private readonly NoticeList problems = new();
    private readonly OrderDetail detail;
    private readonly Timer typing = new() { Interval = WaitWhileTyping };

    private bool showsBin;
    private string? wanted;

    public OrdersPage(IShopHost host) : base(host, "Đơn hàng")
    {
        desk = new OrderDesk(Session);
        listRead = NewRead();
        orderRead = NewRead();
        pictureRead = NewRead();
        work = NewRead();
        printing = NewRead();
        detail = new OrderDetail { Dock = DockStyle.Right, Width = DetailWidth };
        BuildToolbar();
        BuildList();
        Arrange();
        ConnectDetail();
        typing.Tick += (_, _) => Refill();
    }

    public override void OnShown() => Refill();

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (detail is not null)
            detail.Width = Width < 1100 ? NarrowDetailWidth : DetailWidth;
    }

    public override bool HandleShortcut(Keys keys)
    {
        switch (keys)
        {
            case Keys.Control | Keys.F:
                search.Input.Focus();
                return true;
            case Keys.Control | Keys.N:
                Host.StartNew(PageId.Sign);
                return true;
            case Keys.Control | Keys.P when detail.Order is not null && !showsBin:
                Print(PrintKind.Quote);
                return true;
            default:
                return false;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            typing.Dispose();
        base.Dispose(disposing);
    }

    private void BuildToolbar()
    {
        var all = new (string Name, OrderStatus? Status)[] { ("Mọi trạng thái", null) }
            .Concat(StatusText.All.Select(item => (StatusText.Of(item), (OrderStatus?)item))).ToList();
        status.SetItems(all, item => item.Item1);
        status.SelectedIndex = 0;
        status.AccessibleName = "Trạng thái";
        status.Picked += (_, _) => Refill();
        search.AccessibleName = "Tìm đơn";
        search.ValueChanged += (_, _) =>
        {
            typing.Stop();
            typing.Start();
        };
        bin.Click += (_, _) => SwitchBin();
        var add = new PrimaryButton("Đơn mới", IconKind.Add) { Margin = new Padding(0) };
        add.Click += (_, _) => ShowNewMenu(add);
        Actions.Controls.Add(add);
    }

    private void ShowNewMenu(Control button)
    {
        var menu = new ShopMenu();
        menu.Add("Làm biển chữ nổi", () => Host.StartNew(PageId.Sign));
        menu.Add("Báo giá cắt laser", () => Host.StartNew(PageId.Laser));
        menu.ShowUnder(button);
    }

    private void BuildList()
    {
        list.Dock = DockStyle.Fill;
        list.RowTemplate.Height = CustomerCell.RowHeight;
        list.AddText("number", "Số đơn", 116);
        list.AddPainted("customer", "Khách và nội dung", 200, CustomerCell.Draw, fill: 10);
        list.AddText("total", "Tổng tiền", 120, isRight: true);
        list.AddText("due", "Hạn giao", 100);
        list.AddPainted("status", "Trạng thái", 124, (graphics, box, tag) =>
            StatusChip.Draw(graphics, box, ((OrderSummary)tag!).Status));
        list.SelectionChanged += (_, _) => ShowSelected();
        list.RowActivated += (_, _) => OpenSelected();
    }

    private void Arrange()
    {
        var toolbar = Ui.Columns(Theme.Gap, [1, 0, 0], search, status, bin);
        toolbar.Dock = DockStyle.Top;
        toolbar.Padding = new Padding(0, 0, 0, Theme.Space);
        problems.Dock = DockStyle.Bottom;
        var left = new Card { Dock = DockStyle.Fill };
        left.Controls.Add(list);
        left.Controls.Add(problems);
        left.Controls.Add(toolbar);
        toolbar.TabIndex = 0;
        list.TabIndex = 1;
        Body.Controls.Add(left);
        Body.Controls.Add(new Panel { Dock = DockStyle.Right, Width = Theme.Space });
        Body.Controls.Add(detail);
        left.TabIndex = 0;
        detail.TabIndex = 1;
    }

    private void ConnectDetail()
    {
        detail.OpenRequested += (_, _) => OpenSelected();
        detail.StatusPicked += ChangeStatus;
        detail.DuplicateRequested += (_, _) => Duplicate();
        detail.RemoveRequested += (_, _) => Remove();
        detail.BringBackRequested += (_, _) => BringBack();
        detail.PrintRequested += Print;
        detail.TemplateRequested += (_, _) => PrintTemplate();
    }

    private void SwitchBin()
    {
        showsBin = !showsBin;
        bin.Text = showsBin ? "Về danh sách đơn" : "Đơn đã xoá";
        bin.Icon = showsBin ? IconKind.Orders : IconKind.Trash;
        SetHeading(showsBin ? "Đơn đã xoá" : Title);
        Refill();
    }

    private void Refill()
    {
        typing.Stop();
        var query = new OrderQuery
        {
            Text = search.Value,
            Status = (((string, OrderStatus?)?)status.SelectedValue)?.Item2,
        };
        var fromBin = showsBin;
        wanted = (list.SelectedTag as OrderSummary)?.Number ?? wanted;
        listRead.Start(() => fromBin ? Session.Orders.FindRemoved(query) : Session.Orders.Find(query),
            found => ShowList(found, query));
    }

    private void ShowList(OrderList found, OrderQuery query)
    {
        list.EmptyText = EmptyText(query);
        list.Rows.Clear();
        var today = DateOnly.FromDateTime(DateTime.Today);
        foreach (var order in found.Orders.Take(MostShown))
        {
            var row = list.AddRow(order, order.Number, StatusText.CustomerOf(order),
                VietnameseMoney.Format(order.TotalVnd), DueOf(order, today), StatusText.Of(order.Status));
            row.Cells["due"].ToolTipText = order.DueOn?.ToString("dd/MM/yyyy") ?? "";
            if (IsLate(order, today))
                row.Cells["due"].Style.ForeColor = row.Cells["due"].Style.SelectionForeColor = Theme.Warning;
        }
        problems.Show(NoticesOf(found));
        list.SelectTag(found.Orders.FirstOrDefault(order => order.Number == wanted) ?? found.Orders.FirstOrDefault());
        ShowSelected();
    }

    private static List<Notice> NoticesOf(OrderList found)
    {
        var notices = found.Problems.Take(3).Select(problem => new Notice(NoticeLevel.Warning, problem.Text)).ToList();
        if (found.Orders.Count > MostShown)
        {
            notices.Add(new Notice(NoticeLevel.Info,
                $"Đang hiện {MostShown} đơn mới nhất trong {found.Orders.Count} đơn. Gõ tên khách để tìm đơn cũ."));
        }
        return notices;
    }

    private string EmptyText(OrderQuery query) => query.Text.Length > 0 || query.Status is not null
        ? "Không có đơn nào khớp. Gõ ít chữ hơn hoặc chọn Mọi trạng thái."
        : showsBin ? "Chưa xoá đơn nào." : "Chưa có đơn nào. Bấm Đơn mới để bắt đầu.";

    private static bool IsLate(OrderSummary order, DateOnly today) => order.DueOn <= today
        && order.Status is OrderStatus.Accepted or OrderStatus.InProduction or OrderStatus.Cut;

    private static string DueOf(OrderSummary order, DateOnly today)
    {
        if (order.DueOn is not { } due)
            return "";
        return order.Status is OrderStatus.Accepted or OrderStatus.InProduction or OrderStatus.Cut
            ? DueText.Of(due, today)
            : due.ToString("dd/MM/yyyy");
    }

    private void ShowSelected()
    {
        if (list.SelectedTag is not OrderSummary summary)
        {
            detail.Show(null, false);
            return;
        }
        wanted = summary.Number;
        if (showsBin)
            detail.ShowRemoved(summary);
        else
            orderRead.Start(() => Session.Orders.Load(summary.Number), ShowOrder);
    }

    private void ShowOrder(Order order)
    {
        detail.Show(order, true);
        pictureRead.Start(() => desk.PictureOf(order), detail.ShowPicture);
    }

    private void OpenSelected()
    {
        if (!showsBin && list.SelectedTag is OrderSummary summary)
            work.Start(() => Session.Orders.Load(summary.Number), Host.OpenOrder);
    }

    private void ChangeStatus(OrderStatus to)
    {
        if (detail.Order is not { } order)
            return;
        work.Start(() => desk.QuestionFor(order, to), question =>
        {
            if (question is not null && !Ui.Ask(this, question, StatusText.Of(to)))
            {
                ShowOrder(order);
                return;
            }
            work.Start(() => desk.ChangeStatus(order.Number, to), changed =>
            {
                Host.Toast(OrderDesk.LostItsSheets(order, changed)
                    ? $"Đơn {changed.Number}: tấm thừa của đơn đã sang đơn khác, mở đơn và xếp tấm lại."
                    : $"Đơn {changed.Number}: {StatusText.Of(changed.Status)}");
                Refill();
            }, error =>
            {
                Ui.Tell(this, error.Message);
                Refill();
            });
        });
    }

    private void Duplicate()
    {
        if (detail.Order is not { } order || !ProductLicense.Allows(this, LicensedAction.CreateOrder))
            return;
        work.Start(() => desk.Duplicate(order.Number), copy =>
        {
            Host.Toast($"Đã nhân bản thành đơn {copy.Number}");
            wanted = copy.Number;
            list.ClearSelection();
            Refill();
        });
    }

    private void Remove()
    {
        if (detail.Order is not { } order)
            return;
        work.Start(() =>
        {
            desk.Remove(order.Number);
            return order.Number;
        }, number =>
        {
            Host.Toast($"Đã xoá đơn {number}", "Hoàn tác", () => Return(number));
            Refill();
        });
    }

    private void BringBack()
    {
        if (list.SelectedTag is OrderSummary summary)
            Return(summary.Number);
    }

    private void Return(string number) => work.Start(() =>
    {
        desk.BringBack(number);
        return number;
    }, returned =>
    {
        Host.Toast($"Đơn {returned} đã trở lại danh sách");
        wanted = returned;
        Refill();
    });

    private void Print(PrintKind kind)
    {
        if (detail.Order is not { } order)
            return;
        if (OrderPrints.WhyNot(kind, order) is { } reason)
        {
            Ui.Tell(this, reason);
            return;
        }
        detail.IsPrinting = true;
        printing.Start(() => new OrderPrints(Session).Write(kind, order), path => Launcher.Open(this, path),
            onEnd: () => detail.IsPrinting = false);
    }

    private void PrintTemplate()
    {
        if (detail.Order is not { } order)
            return;
        printing.Start(() => new OrderPrints(Session).BuildsOf(order), signs =>
        {
            using var dialog = new TemplateDialog(signs);
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
                return;
            printing.Start(() => new OrderPrints(Session).WriteTemplate(order, dialog.Sign, dialog.Settings),
                path => Launcher.Open(this, path));
        });
    }
}
