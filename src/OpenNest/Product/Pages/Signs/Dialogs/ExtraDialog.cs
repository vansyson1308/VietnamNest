#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Model;

namespace OpenNest.Product.Pages.Signs.Dialogs;

/// <summary>One thing sold beside the signs: its name, its price and, for the shop alone, what it costs.</summary>
internal sealed class ExtraDialog : ShopDialog
{
    private static readonly string[] Common = ["Lắp đặt", "Khung sắt", "Vận chuyển", "Thiết kế"];

    private readonly TextField name = new("Ví dụ: Lắp đặt tại chỗ");
    private readonly MoneyBox price = new();
    private readonly MoneyBox cost = new() { MayBeEmpty = true, Hint = "để trống nếu chưa biết" };
    private readonly ExtraItem? before;

    public ExtraDialog(ExtraItem? item, bool asksCost) : base(item is null ? "Thêm khoản" : "Sửa khoản", 500)
    {
        before = item;
        List<Control> fields = [Ui.Row(6, [.. Common.Select(NameButton)]), Ui.Field("Ghi trên báo giá", name),
            Ui.Field("Giá báo khách", price)];
        if (asksCost)
            fields.Add(Ui.Field("Vốn của xưởng (không in ra)", cost));
        SetContent(Ui.Stack(Theme.Space, [.. fields]));
        AddConfirm(item is null ? "Thêm" : "Lưu");
        AddCancel();
        if (item is null)
            return;
        name.Fill(item.Name);
        price.Value = item.PriceVnd;
        cost.Value = item.CostVnd > 0 ? item.CostVnd : null;
    }

    public ExtraItem Item => new(name.Value, price.Value ?? 0,
        cost.Parent is null ? before?.CostVnd ?? 0 : cost.Value ?? 0);

    private Control NameButton(string text)
    {
        var button = new QuietButton(text);
        button.Click += (_, _) =>
        {
            name.Fill(text);
            name.Error = null;
            price.Input.Focus();
        };
        return button;
    }

    protected override bool Confirm()
    {
        name.Error = name.Value.Length == 0 ? "Gõ tên khoản này." : null;
        if (price.Value is null)
            price.Error = "Gõ số tiền, ví dụ 500k hoặc 1.5tr";
        return name.Error is null && price.IsValid && cost.IsValid;
    }
}
