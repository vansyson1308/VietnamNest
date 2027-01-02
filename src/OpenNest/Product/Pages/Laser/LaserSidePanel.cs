#nullable enable
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.LaserQuotes;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages.Laser;

/// <summary>
/// The column at the right: who it is for, how it is charged, what it comes to, and the one button that
/// does the next step.
/// </summary>
internal sealed class LaserSidePanel : Panel
{
    private static readonly (SheetCharge Charge, string Name)[] Charges =
    [
        (SheetCharge.WholeSheets, "Khách trả nguyên tấm"),
        (SheetCharge.UsedArea, "Khách trả phần dùng"),
        (SheetCharge.CustomerSupplied, "Khách mang tấm đến"),
    ];

    private static readonly string[] UsualExtras = ["Chấn", "Sơn tĩnh điện", "Vận chuyển"];

    private readonly LaserDesk desk;
    private readonly TextField customer = new("Tên khách");
    private readonly TextField phone = new("Số điện thoại");
    private readonly TextField due = new("20/1");
    private readonly ChoiceBox charge = new();
    private readonly NumberBox discount = new("%", 0, 100) { MayBeEmpty = true };
    private readonly CheckBox rush = new() { AutoSize = true, Margin = new Padding(0) };
    private readonly LinkButton addExtra = new("Thêm việc khác", IconKind.Add);
    private readonly TableLayoutPanel extras = Ui.Stack(0);
    private readonly AmountList amounts = new();
    private readonly LinkButton todaysPrices = new("Tính lại theo giá hôm nay");
    private readonly Label total = Ui.Text("", Theme.Figure);
    private readonly Label totalNote = Ui.Muted("");
    private readonly Label hint = Ui.Text("", Theme.Small, Theme.Muted);
    private readonly PrimaryButton main = new("Xếp tấm");
    private readonly LinkButton copy = new("Chép tin nhắn", IconKind.Copy);
    private readonly LinkButton save = new("Chỉ lưu", IconKind.Save);
    private readonly LinkButton undoCut = new("Chưa cắt", IconKind.Undo);
    private bool isBusy;
    private bool isFilling;
    private LaserDraft? shownDraft;

    public LaserSidePanel(LaserDesk desk)
    {
        this.desk = desk;
        charge.SetItems(Charges, item => item.Name);
        main.ButtonHeight = 44;
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(0, 0, 0, Theme.Gap) };
        var cards = Ui.Stack(Theme.Gap + 4, Boxed(OrderFields()), Boxed(AmountFields()));
        cards.Dock = DockStyle.Top;
        scroll.Controls.Add(cards);
        var bottom = TotalCard();
        Controls.Add(scroll);
        Controls.Add(bottom);
        (scroll.TabIndex, bottom.TabIndex) = (0, 1);
        Ui.Tip(undoCut, "Lấy lại dấu Đã cắt và đưa tấm thừa của đơn này ra khỏi kho");
        Listen();
    }

    /// <summary>The main button was pressed: do <see cref="LaserDeskView.Next"/>.</summary>
    public event EventHandler? NextRequested;
    public event EventHandler? SaveRequested;
    public event EventHandler? CopyRequested;
    public event EventHandler? UndoCutRequested;

    /// <summary>While something runs, nothing else may be started.</summary>
    public bool IsBusy
    {
        get => isBusy;
        set
        {
            isBusy = value;
            ShowButtons();
        }
    }

    public void ShowDesk()
    {
        isFilling = true;
        var draft = desk.Draft;
        var isOther = shownDraft is null || shownDraft.OrderNumber != draft.OrderNumber || draft.IsEmpty;
        FillUnlessTyping(customer, draft.Customer.Name, isOther);
        FillUnlessTyping(phone, draft.Customer.Phone, isOther);
        FillUnlessTyping(due, DayText.Format(draft.DueOn), isOther);
        charge.Select(Charges.First(item => item.Charge == draft.SheetCharge));
        if (!discount.Input.Focused)
            discount.Value = draft.DiscountPercent;
        discount.Hint = PriceText.Number(desk.View.Quote.DiscountPercent);
        rush.Checked = draft.Rush;
        if (shownDraft?.Extras != draft.Extras)
            ShowExtras();
        shownDraft = draft;
        isFilling = false;

        var isOpen = !desk.View.IsLocked;
        foreach (var field in new Control[] { customer, phone, due, charge, discount, rush, extras, addExtra })
            field.Enabled = isOpen;
        amounts.Show(desk.View.Quote);
        ShowTotal();
        ShowButtons();
    }

    public void SetRushPercent(double percent) =>
        rush.Text = percent > 0 ? $"Lấy gấp, thêm {PriceText.Number(percent)}%" : "Lấy gấp";

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            Privacy.Changed -= ShowOrHideProfit;
        base.Dispose(disposing);
    }

    private static Card Boxed(Control content)
    {
        content.Dock = DockStyle.Top;
        var card = new Card { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        card.Controls.Add(content);
        return card;
    }

    private Control OrderFields()
    {
        var reductions = Ui.Columns(Theme.Space, [2, 3], Ui.Field("Chiết khấu", discount), rush);
        // On the line of the field beside it, not of that field and its label together.
        rush.Margin = new Padding(0, 28, 0, 0);
        return Ui.Stack(Theme.Gap, Ui.Field("Khách", customer),
            Ui.Columns(Theme.Gap, [3, 2], Ui.Field("Điện thoại", phone), Ui.Field("Hẹn giao", due)),
            Ui.Field("Tiền vật tư", charge), reductions, extras, addExtra);
    }

    private Control AmountFields() => Ui.Stack(Theme.Gap, amounts, todaysPrices);

    private Card TotalCard()
    {
        var links = Ui.Row(0, copy, save, undoCut);
        total.AutoSize = false;
        total.Height = total.PreferredHeight;
        total.TextAlign = ContentAlignment.MiddleRight;
        var sum = Ui.Columns(Theme.Gap, [0, 1], Ui.Text("Tổng", Theme.BodyBold, Theme.Muted), total);
        var content = Ui.Stack(6, sum, totalNote, hint, main, links);
        main.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        var card = Boxed(content);
        card.Dock = DockStyle.Bottom;
        return card;
    }

    private void Listen()
    {
        customer.ValueChanged += (_, _) => EditCustomer(known => known with { Name = customer.Value });
        phone.ValueChanged += (_, _) => EditCustomer(known => known with { Phone = phone.Value });
        due.ValueChanged += (_, _) => EditDay();
        due.Input.Leave += (_, _) => due.Fill(DayText.Format(desk.Draft.DueOn));
        charge.Picked += (_, _) => desk.Edit(draft => draft with
        {
            SheetCharge = (((SheetCharge Charge, string Name))charge.SelectedValue!).Charge,
        });
        discount.ValueChanged += (_, _) =>
        {
            if (discount.IsValid)
                desk.Edit(draft => draft with { DiscountPercent = discount.Value });
        };
        rush.CheckedChanged += (_, _) =>
        {
            if (!isFilling)
                desk.Edit(draft => draft with { Rush = rush.Checked });
        };
        addExtra.Click += (_, _) => AddExtra();
        todaysPrices.Click += (_, _) => desk.UseTodaysPrices();
        main.Click += (_, _) => NextRequested?.Invoke(this, EventArgs.Empty);
        save.Click += (_, _) => SaveRequested?.Invoke(this, EventArgs.Empty);
        copy.Click += (_, _) => CopyRequested?.Invoke(this, EventArgs.Empty);
        undoCut.Click += (_, _) => UndoCutRequested?.Invoke(this, EventArgs.Empty);
        Privacy.Changed += ShowOrHideProfit;
    }

    private void ShowOrHideProfit(object? sender, EventArgs e) => ShowTotal();

    private static void FillUnlessTyping(TextField field, string text, bool isOther)
    {
        if (isOther || !field.Input.Focused)
            field.Fill(text);
    }

    private void EditCustomer(Func<Customer, Customer> change) =>
        desk.Edit(draft => draft with { Customer = change(draft.Customer) });

    private void EditDay()
    {
        var day = DayText.Parse(due.Value, DateOnly.FromDateTime(DateTime.Today));
        due.Error = day is null && due.Value.Length > 0 ? "Ví dụ 20/1" : null;
        if (due.Error is null)
            desk.Edit(draft => draft with { DueOn = day });
    }

    private void AddExtra()
    {
        using var dialog = new ExtraDialog(addExtra.Text, UsualExtras, asksCost: !Privacy.HidesCosts);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        var line = QuoteBuilder.Extra(dialog.Item.Name, dialog.Item.PriceVnd, dialog.Item.CostVnd);
        desk.Edit(draft => draft with { Extras = [.. draft.Extras, line] });
    }

    private void ShowExtras()
    {
        extras.SuspendLayout();
        foreach (var old in extras.Controls.Cast<Control>().ToList())
            old.Dispose();
        extras.RowStyles.Clear();
        extras.RowCount = 0;
        foreach (var line in desk.Draft.Extras)
            Ui.AddRow(extras, ExtraRow(line));
        extras.Visible = desk.Draft.Extras.Count > 0;
        extras.ResumeLayout();
    }

    private Control ExtraRow(QuoteLine line)
    {
        var remove = new IconButton(IconKind.Close, $"Bỏ {line.Description}");
        remove.Click += (_, _) => desk.Edit(draft => draft with
        {
            Extras = draft.Extras.Where(kept => !ReferenceEquals(kept, line)).ToList(),
        });
        var text = Ui.Text($"{line.Description}, {VietnameseMoney.Format(line.AmountVnd)}", Theme.Small);
        return Ui.Columns(Theme.Gap, [1], text, remove);
    }

    private void ShowTotal()
    {
        var quote = desk.View.Quote;
        total.Text = VietnameseMoney.Format(quote.TotalVnd);
        var showsProfit = !Privacy.HidesCosts && quote.CostVnd > 0;
        totalNote.Text = (quote.VatPercent is > 0 and var percent ? $"Gồm VAT {percent}%" : "Chưa tách VAT")
            + (showsProfit ? ProfitOf(quote) : "");
        totalNote.ForeColor = showsProfit && quote.ProfitVnd < 0 ? Theme.Problem : Theme.Muted;
        todaysPrices.Visible = desk.View is { ShowsSavedPrices: true, IsLocked: false };
    }

    private string ProfitOf(Quote quote) => desk.View.Estimate.CostIsComplete || desk.View.ShowsSavedPrices
        ? $", {(quote.ProfitVnd < 0 ? "lỗ" : "lãi")} chừng "
            + $"{VietnameseMoney.Format(System.Math.Abs(quote.ProfitVnd))} "
            + $"({PriceText.Number(System.Math.Abs(quote.Margin) * 100, 0)}%)"
            + QuoteBuilder.MissingCostNote(quote)
        : ". Chưa tính được lãi, thiếu tốc độ cắt hoặc giá vốn.";

    private void ShowButtons()
    {
        var view = desk.View;
        main.Text = NameOf(view.Next);
        main.Enabled = view.CanDoNext && !isBusy;
        hint.Text = view.NextHint;
        copy.Enabled = view.Quote.TotalVnd > 0;
        save.Visible = !view.IsLocked;
        save.Enabled = view.CanSave && view.IsChanged && !isBusy;
        undoCut.Visible = desk.Order?.Status == OrderStatus.Cut;
        undoCut.Enabled = !isBusy;
    }

    private static string NameOf(LaserStep step) => step switch
    {
        LaserStep.AddFiles => "Chọn file",
        LaserStep.ChooseMaterials => "Tới dòng còn thiếu",
        LaserStep.ConfirmGuesses => "Đúng hết",
        LaserStep.LayOut => "Xếp tấm",
        LaserStep.SaveQuote => "Lưu và in báo giá",
        LaserStep.ExportCutting => "Xuất file cắt",
        LaserStep.MarkCut => "Đã cắt xong",
        _ => "Làm báo giá mới",
    };
}
