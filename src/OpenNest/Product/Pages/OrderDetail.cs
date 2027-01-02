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
using Region = VietnamNest.Shop.Shapes.Region;

namespace OpenNest.Product.Pages;

/// <summary>The order picked in the list: who, what, how much, and what can be done with it.</summary>
internal sealed class OrderDetail : Card
{
    private const int MostLines = 6;

    private readonly Label number = Ui.Text("", Theme.Title);
    private readonly Label customer = Ui.Text("", Theme.BodyBold);
    private readonly Label contact = Ui.Muted("");
    private readonly ChoiceBox status = new() { Width = 170 };
    private readonly ShapeThumbnail picture = new() { Height = 80, Visible = false };
    private readonly AmountRows summary = new();
    private readonly PrimaryButton open = new("Mở đơn", IconKind.Edit);
    private readonly QuietButton print = new("In", IconKind.Print);
    private readonly QuietButton duplicate = new("Nhân bản", IconKind.Copy);
    private readonly DangerButton remove = new("Xoá", IconKind.Trash);
    private readonly PrimaryButton bringBack = new("Khôi phục đơn", IconKind.Undo);
    private readonly Label empty = Ui.Text("Chọn một đơn để xem.", null, Theme.Muted);
    private readonly TableLayoutPanel statusRow;
    private readonly TableLayoutPanel actions;
    private readonly TableLayoutPanel content;
    private bool hasPicture;

    public OrderDetail()
    {
        Padding = new Padding(Theme.Wide);
        status.SetItems(StatusText.All, StatusText.Of);
        status.AccessibleName = "Trạng thái";
        status.Picked += (_, _) => StatusPicked?.Invoke((OrderStatus)status.SelectedValue!);
        open.Click += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
        duplicate.Click += (_, _) => DuplicateRequested?.Invoke(this, EventArgs.Empty);
        remove.Click += (_, _) => RemoveRequested?.Invoke(this, EventArgs.Empty);
        bringBack.Click += (_, _) => BringBackRequested?.Invoke(this, EventArgs.Empty);
        print.Click += (_, _) => ShowPrintMenu();
        statusRow = Ui.Columns(Theme.Gap, [0, 1], Ui.Text("Trạng thái", null, Theme.Muted), status);
        actions = Ui.Stack(Theme.Gap, Ui.Row(Theme.Gap, open, print), Ui.Row(Theme.Gap, duplicate, remove));
        content = Ui.Stack(Theme.Space, Ui.Stack(2, number, customer, contact), picture, statusRow, summary, actions,
            bringBack);
        content.Dock = DockStyle.Top;
        empty.Dock = DockStyle.Top;
        var inside = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        inside.Controls.Add(content);
        inside.Controls.Add(empty);
        Controls.Add(inside);
        Show(null, false);
        Privacy.Changed += PrivacyChanged;
    }

    public event EventHandler? OpenRequested;
    public event EventHandler? DuplicateRequested;
    public event EventHandler? RemoveRequested;
    public event EventHandler? BringBackRequested;
    public event EventHandler? TemplateRequested;
    public event Action<OrderStatus>? StatusPicked;
    public event Action<PrintKind>? PrintRequested;

    /// <summary>The order shown, or null for none or a removed one.</summary>
    public Order? Order { get; private set; }

    public bool IsPrinting
    {
        set
        {
            print.Enabled = !value;
            print.Text = value ? "Đang in..." : "In";
        }
    }

    public void Show(Order? order, bool mayChange)
    {
        Order = order;
        ShowParts(order is not null, mayChange, isRemoved: false);
        if (order is null)
            return;
        ShowCustomer(order.Number, order.Customer.Name, order.Customer.Phone);
        status.Select(order.Status);
        ShowAmounts();
    }

    /// <summary>Shows what the order looks like, where the panel is high enough for it.</summary>
    public void ShowPicture(Region shape)
    {
        if (Order is null)
            return;
        picture.Show(shape);
        hasPicture = !shape.IsEmpty;
        FitPicture();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        FitPicture();
    }

    private void FitPicture()
    {
        picture.Visible = hasPicture;
        var room = ClientSize.Height - Padding.Vertical;
        if (hasPicture && content.GetPreferredSize(new Size(content.Width, 0)).Height > room)
            picture.Visible = false;
    }

    public void ShowRemoved(OrderSummary order)
    {
        Order = null;
        ShowParts(true, false, isRemoved: true);
        ShowCustomer(order.Number, order.CustomerName, order.CustomerPhone);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            Privacy.Changed -= PrivacyChanged;
        base.Dispose(disposing);
    }

    private void PrivacyChanged(object? sender, EventArgs e) => ShowAmounts();

    private void ShowAmounts()
    {
        if (Order is not null)
            summary.Show(QuoteRows.Of(Order, MostLines, Privacy.HidesCosts));
    }

    private void ShowParts(bool hasOrder, bool mayChange, bool isRemoved)
    {
        SuspendLayout();
        content.Visible = hasOrder;
        picture.Visible = hasPicture = false;
        empty.Visible = !hasOrder;
        statusRow.Visible = summary.Visible = actions.Visible = mayChange;
        bringBack.Visible = isRemoved;
        ResumeLayout();
    }

    private void ShowCustomer(string orderNumber, string name, string phone)
    {
        number.Text = orderNumber;
        customer.Text = name.Length > 0 ? name : "Khách chưa ghi tên";
        contact.Text = phone.Length > 0 ? phone : "Chưa có số điện thoại";
    }

    private void ShowPrintMenu()
    {
        if (Order is not { } order)
            return;
        var menu = new ShopMenu();
        foreach (var kind in Enum.GetValues<PrintKind>())
            menu.Add(OrderPrints.NameOf(kind), () => PrintRequested?.Invoke(kind));
        menu.Add("Dưỡng lắp tỉ lệ 1:1", () => TemplateRequested?.Invoke(this, EventArgs.Empty), order.Signs.Count > 0);
        menu.ShowUnder(print);
    }
}

/// <summary>The lines of a quote with their amounts, the total, and what the shop earns on it.</summary>
internal static class QuoteRows
{
    public static IEnumerable<AmountRow> Of(Order order, int mostLines, bool hidesCosts)
    {
        var quote = order.Quote;
        foreach (var line in quote.Lines.Take(mostLines))
            yield return new AmountRow(line.Description, VietnameseMoney.Format(line.AmountVnd));
        if (quote.Lines.Count > mostLines)
        {
            var rest = quote.Lines.Skip(mostLines).Sum(line => line.AmountVnd);
            yield return new AmountRow($"{quote.Lines.Count - mostLines} dòng khác", VietnameseMoney.Format(rest));
        }
        if (quote.DiscountVnd != 0)
            yield return new AmountRow(QuoteBuilder.DiscountName(quote), VietnameseMoney.Format(-quote.DiscountVnd));
        if (quote.VatPercent is { } vat)
            yield return new AmountRow($"Thuế GTGT {vat}%", VietnameseMoney.Format(quote.VatVnd));
        yield return new AmountRow("Tổng cộng", VietnameseMoney.Format(quote.TotalVnd))
        {
            IsTotal = true,
            StartsGroup = true
        };
        if (!hidesCosts && quote.CostVnd > 0)
        {
            yield return new AmountRow("Giá vốn", VietnameseMoney.Format(quote.CostVnd)) { Color = Theme.Muted };
            yield return ProfitOf(quote);
        }
        if (order.UsesSamplePrices)
            yield return new AmountRow("Tính bằng giá mẫu", "") { Color = Theme.Warning };
    }

    private static AmountRow ProfitOf(Quote quote)
    {
        if (quote.ProfitVnd < 0)
            return new AmountRow("Lỗ", VietnameseMoney.Format(-quote.ProfitVnd)) { Color = Theme.Problem };
        var percent = PriceText.Number(quote.Margin * 100, 0);
        return new AmountRow("Lãi trước thuế", $"{VietnameseMoney.Format(quote.ProfitVnd)} ({percent}%)")
        {
            Color = Theme.Good,
            Detail = QuoteBuilder.LinesWithoutCost(quote) is > 0 and var count ? $"chưa trừ vốn {count} khoản" : "",
        };
    }
}
