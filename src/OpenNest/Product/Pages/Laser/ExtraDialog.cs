#nullable enable
using System.Collections.Generic;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages.Laser;

/// <summary>Asks for one more line of the quote: bending, painting, delivery.</summary>
internal sealed class ExtraDialog : ShopDialog
{
    private readonly TextField name = new("Chấn, sơn tĩnh điện, vận chuyển...");
    private readonly MoneyBox amount = new();
    private readonly MoneyBox cost = new() { MayBeEmpty = true, Hint = "để trống nếu chưa biết" };

    public ExtraDialog() : base("Thêm việc khác")
    {
        List<Control> fields = [Ui.Field("Việc gì", name), Ui.Field("Tính khách bao nhiêu", amount)];
        if (!Privacy.HidesCosts)
            fields.Add(Ui.Field("Vốn của xưởng (không in ra)", cost));
        SetContent(Ui.Stack(Theme.Space, [.. fields]));
        AddConfirm("Thêm vào báo giá", IconKind.Add);
        AddCancel();
    }

    /// <summary>The line to add once the dialog closed with OK.</summary>
    public QuoteLine? Line { get; private set; }

    protected override bool Confirm()
    {
        name.Error = name.Value.Length == 0 ? "Gõ tên việc để khách hiểu." : null;
        var money = amount.Value ?? 0;
        if (name.Error is not null || money <= 0 || !cost.IsValid)
        {
            (name.Error is not null ? name.Input : amount.Input).Focus();
            return false;
        }
        Line = QuoteBuilder.Extra(name.Value, money, cost.Value ?? 0);
        return true;
    }
}
