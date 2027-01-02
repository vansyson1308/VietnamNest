#nullable enable
using System;
using System.Globalization;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Model;
using OpenNest.Product.Pages.Signs.Widgets;

namespace OpenNest.Product.Pages.Signs.Dialogs;

/// <summary>Discount, tax, the day it is due and a note for the order.</summary>
internal sealed class TermsDialog : ShopDialog
{
    private static readonly int?[] Rates = [null, 0, 8, 10];

    private readonly NumberBox discount = new("%", 0, 100, 1) { MayBeEmpty = true, Hint = "0" };
    private readonly SegmentBar vat = new("Không tách", "0%", "8%", "10%");
    private readonly TextField due = new("ngày/tháng/năm, ví dụ 25/01/2027");
    private readonly TextField notes = new("In trên phiếu sản xuất", 3);

    public TermsDialog(SignInput input) : base("Giảm giá, VAT, hẹn giao")
    {
        discount.Value = input.DiscountPercent > 0 ? input.DiscountPercent : null;
        vat.SelectedIndex = System.Math.Max(0, Array.IndexOf(Rates, input.VatPercent));
        due.Fill(input.DueOn?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "");
        notes.Fill(input.Notes);
        notes.Input.ScrollBars = ScrollBars.None;
        SetContent(Ui.Stack(Theme.Space, Ui.Field("Giảm giá cho khách", discount), Ui.Field("VAT", vat),
            Ui.Field("Hẹn giao", due), Ui.Field("Ghi chú", notes)));
        AddConfirm("Xong");
        AddCancel();
    }

    public SignInput Apply(SignInput input) => input with
    {
        DiscountPercent = discount.Value ?? 0,
        VatPercent = Rates[vat.SelectedIndex],
        DueOn = DayText.Parse(due.Value, DateOnly.FromDateTime(DateTime.Today)),
        Notes = notes.Value,
    };

    protected override bool Confirm()
    {
        var isWrong = due.Value.Length > 0 && DayText.Parse(due.Value, DateOnly.FromDateTime(DateTime.Today)) is null;
        due.Error = isWrong ? "Gõ ngày như 25/01/2027 hoặc 25/1" : null;
        return !isWrong && discount.IsValid;
    }
}
