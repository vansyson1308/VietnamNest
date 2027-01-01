#nullable enable
using OpenNest.Product.Controls;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages.Laser;

/// <summary>Asks for one more line of the quote: bending, painting, delivery.</summary>
internal sealed class ExtraDialog : ShopDialog
{
    private readonly TextField name = new("Chấn, sơn tĩnh điện, vận chuyển...");
    private readonly MoneyBox amount = new();

    public ExtraDialog() : base("Thêm việc khác")
    {
        SetContent(Ui.Stack(Theme.Space, Ui.Field("Việc gì", name), Ui.Field("Tính khách bao nhiêu", amount)));
        AddConfirm("Thêm vào báo giá", IconKind.Add);
        AddCancel();
    }

    /// <summary>The line to add once the dialog closed with OK.</summary>
    public QuoteLine? Line { get; private set; }

    protected override bool Confirm()
    {
        name.Error = name.Value.Length == 0 ? "Gõ tên việc để khách hiểu." : null;
        var money = amount.Value ?? 0;
        if (name.Error is not null || money <= 0)
        {
            (name.Error is not null ? name.Input : amount.Input).Focus();
            return false;
        }
        Line = QuoteBuilder.Extra(name.Value, money);
        return true;
    }
}
