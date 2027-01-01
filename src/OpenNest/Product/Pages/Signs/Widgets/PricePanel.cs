#nullable enable
using System;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Dialogs;
using OpenNest.Product.Pages.Signs.Model;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product.Pages.Signs.Widgets;

/// <summary>The right side: what to ask for the sign, what the whole order comes to, and the next step.</summary>
internal sealed class PricePanel : Panel
{
    private readonly SignDesk desk;
    private readonly ShopSession session;
    private readonly PriceOptions options = new();
    private readonly MoneyBox own = new() { MayBeEmpty = true, Width = 150, Hint = "giá khác" };
    private readonly LinkButton costLink = new("Xem giá vốn");
    private readonly Label sample = Ui.Text("Đang dùng bảng giá mẫu. Sửa lại ở trang Bảng giá cho đúng giá xưởng.",
        Theme.Small, Theme.Warning);
    private readonly Label kept = Ui.Text("Giữ nguyên giá đã báo khách lúc lưu.", Theme.Small, Theme.Muted);
    private readonly ExtraList extras = new();
    private readonly TotalBox total = new();
    private readonly Label hint = Ui.Muted("");

    public PricePanel(SignDesk desk, ShopSession session)
    {
        (this.desk, this.session) = (desk, session);
        BackColor = Theme.Surface;
        var ownRow = Ui.Columns(Theme.Gap, [1, 0], Ui.Text("Hoặc tự đặt giá 1 bộ"), own);
        var addExtra = new LinkButton("Lắp đặt, khung sắt, khoản khác", IconKind.Add);
        var terms = new LinkButton("Giảm giá, VAT, hẹn giao", IconKind.Edit);
        var top = Ui.Stack(Theme.Gap, Ui.Section("Giá bán biển này"), HideButton, sample, kept, options, ownRow,
            costLink, Ui.Section("Cả đơn"), extras, addExtra, terms);
        top.Dock = DockStyle.Top;
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(Theme.Space) };
        scroll.Controls.Add(top);
        Controls.Add(scroll);
        Controls.Add(Footer());
        HideButton.Click += (_, _) => HideClicked?.Invoke(this, EventArgs.Empty);
        options.Picked += method => desk.Edit(input => input.WithItem(input.Item with { Method = method }));
        own.ValueChanged += (_, _) => PickOwn();
        costLink.Click += (_, _) => ShowCost();
        addExtra.Click += (_, _) => EditExtra(-1);
        terms.Click += (_, _) => EditTerms();
        extras.EditClicked += EditExtra;
        extras.RemoveClicked += index => desk.Edit(input => input with
        {
            Extras = input.Extras.Where((_, i) => i != index).ToList(),
        });
    }

    /// <summary>A customer is coming, or has left.</summary>
    public event EventHandler? HideClicked;

    /// <summary>With a customer beside the screen: no cost, no profit.</summary>
    public bool HidesCost { get; set; }

    public LinkButton HideButton { get; } = new("Ẩn giá vốn (F8)");
    public PrimaryButton StepButton { get; } = new("Xếp tấm") { AutoSize = false, Height = 44 };
    public QuietButton SaveButton { get; } = new("Lưu");
    public QuietButton PrintButton { get; } = new("In");
    public QuietButton MessageButton { get; } = new("Tin Zalo");

    public PriceOptions Options => options;

    public void ShowItem()
    {
        var isOld = desk.IsWorking;
        sample.Visible = session.Prices.IsSample;
        kept.Visible = desk.ShowsSavedQuote;
        options.Show(PriceCards.Of(desk.Offers, desk.Chosen, HidesCost), isOld);
        var ownPrice = desk.Chosen?.Method == PriceMethod.Own ? desk.Chosen.UnitVnd : (long?)null;
        if (own.Value != ownPrice && !own.Input.Focused)
            own.Value = ownPrice;
        costLink.Visible = !HidesCost && desk.Cost is { Lines.Count: > 0 };
        extras.Show(desk.Input.Extras);
        total.Show(desk.Quote, HidesCost, isOld);
        ShowStep();
    }

    private void ShowStep()
    {
        var step = desk.Step;
        StepButton.Text = SignSteps.ButtonText(step);
        StepButton.Enabled = step != SignStep.Type && !desk.IsLayingOut;
        hint.Text = desk.IsLayingOut ? "Đang xếp, xem hình ở giữa." : SignSteps.Hint(step);
        var hasSign = step != SignStep.Type;
        SaveButton.Enabled = hasSign && desk.HasUnsavedWork && !desk.IsWorking;
        PrintButton.Enabled = MessageButton.Enabled = hasSign && !desk.IsWorking;
    }

    private Control Footer()
    {
        var small = Ui.Columns(Theme.Gap, [2, 2, 3], SaveButton, PrintButton, MessageButton);
        foreach (var button in new ShopButton[] { SaveButton, PrintButton, MessageButton })
            (button.AutoSize, button.Height) = (false, Theme.FieldHeight);
        Ui.Tip(SaveButton, "Lưu đơn (Ctrl+S)");
        Ui.Tip(PrintButton, "Báo giá, phiếu sản xuất, phiếu cắt, dưỡng lắp");
        Ui.Tip(MessageButton, "Chép tin báo giá để dán vào Zalo gửi khách");
        StepButton.Margin = new Padding(0);
        var stack = Ui.Stack(Theme.Gap, total, StepButton, hint, small);
        StepButton.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        stack.Dock = DockStyle.Bottom;
        stack.Padding = new Padding(Theme.Space, Theme.Gap, Theme.Space, Theme.Space);
        return stack;
    }

    private void PickOwn()
    {
        if (!own.IsValid)
            return;
        var price = own.Value;
        desk.Edit(input => input.WithItem(price is { } vnd
            ? input.Item with { Method = PriceMethod.Own, OwnPriceVnd = vnd }
            : input.Item with { Method = null, OwnPriceVnd = 0 }), "own-price");
    }

    private void ShowCost()
    {
        using var dialog = new CostDialog(desk.Cost!, desk.Layout is not null);
        dialog.ShowDialog(FindForm());
    }

    private void EditExtra(int index)
    {
        using var dialog = new ExtraDialog(index < 0 ? null : desk.Input.Extras[index], !HidesCost);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        desk.Edit(input => input with
        {
            Extras = index < 0
                ? [.. input.Extras, dialog.Item]
                : input.Extras.Select((item, i) => i == index ? dialog.Item : item).ToList(),
        });
    }

    private void EditTerms()
    {
        using var dialog = new TermsDialog(desk.Input);
        if (dialog.ShowDialog(FindForm()) == DialogResult.OK)
            desk.Edit(dialog.Apply);
    }
}
