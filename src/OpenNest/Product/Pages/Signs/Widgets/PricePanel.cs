#nullable enable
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
    private static readonly string[] UsualExtras = ["Lắp đặt", "Khung sắt", "Vận chuyển", "Thiết kế"];

    private readonly SignDesk desk;
    private readonly ShopSession session;
    private readonly PriceOptions options = new();
    private readonly MoneyBox own = new() { MayBeEmpty = true, Width = 150, Hint = "giá khác" };
    private readonly LinkButton hide = new("Ẩn giá vốn (F8)");
    private readonly LinkButton costLink = new("Xem giá vốn");
    private readonly Label sample = Ui.Text("Giá mẫu, sửa ở trang Bảng giá.", Theme.Small, Theme.Warning);
    private readonly Label kept = Ui.Text("Giữ nguyên giá đã báo khách lúc lưu.", Theme.Small, Theme.Muted);
    private readonly ExtraList extras = new();
    private readonly TotalBox total = new();
    private readonly Label hint = Ui.Muted("");

    public PricePanel(SignDesk desk, ShopSession session)
    {
        (this.desk, this.session) = (desk, session);
        BackColor = Theme.Surface;
        var title = Ui.Columns(Theme.Gap, [1, 0], Ui.Section("Giá bán"), hide);
        var ownRow = Ui.Columns(Theme.Gap, [1, 0], Ui.Text("Tự đặt giá"), own);
        var addExtra = new LinkButton("Lắp đặt, khung sắt...", IconKind.Add);
        var terms = new LinkButton("Giảm giá, VAT, hẹn giao", IconKind.Edit);
        var top = Ui.Stack(Theme.Gap, title, sample, kept, options, ownRow,
            costLink, Ui.Section("Cả đơn"), extras, addExtra, terms);
        top.Dock = DockStyle.Top;
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(Theme.Space) };
        scroll.Controls.Add(top);
        Controls.Add(scroll);
        Controls.Add(Footer());
        hide.Click += (_, _) => Privacy.HidesCosts = !Privacy.HidesCosts;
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

    public PrimaryButton StepButton { get; } = new("Xếp tấm") { AutoSize = false, Height = 44 };
    public QuietButton SaveButton { get; } = new("Lưu");
    public QuietButton PrintButton { get; } = new("In");
    public QuietButton MessageButton { get; } = new("Tin Zalo");

    public PriceOptions Options => options;

    public void ShowItem()
    {
        var isOld = desk.IsWorking;
        // The button itself must not tell the customer what is hidden.
        hide.Text = Privacy.HidesCosts ? "Xem đủ (F8)" : "Ẩn giá vốn (F8)";
        sample.Visible = session.Prices.IsSample && !Privacy.HidesCosts;
        kept.Visible = desk.ShowsSavedQuote;
        options.Show(PriceCards.Of(desk.Offers, desk.Chosen, Privacy.HidesCosts), isOld);
        var ownPrice = desk.Chosen?.Method == PriceMethod.Own ? desk.Chosen.UnitVnd : (long?)null;
        if (own.Value != ownPrice && !own.Input.Focused)
            own.Value = ownPrice;
        costLink.Visible = !Privacy.HidesCosts && desk.Cost is { Lines.Count: > 0 };
        extras.Show(desk.Input.Extras);
        total.Show(desk.Quote, Privacy.HidesCosts, isOld);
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
        using var dialog = new ExtraDialog(index < 0 ? "Thêm khoản" : "Sửa khoản", UsualExtras,
            index < 0 ? null : desk.Input.Extras[index], !Privacy.HidesCosts);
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
