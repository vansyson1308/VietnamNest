#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;

namespace OpenNest.Product.Pages;

/// <summary>Something sold with the goods: installing, bending, delivery.</summary>
public sealed record ExtraItem(string Name, long PriceVnd, long CostVnd = 0);

/// <summary>One thing sold beside the goods: its name, its price and, for the shop alone, what it costs.</summary>
internal sealed class ExtraDialog : ShopDialog
{
    private readonly TextField name = new();
    private readonly MoneyBox price = new();
    private readonly MoneyBox cost = new() { MayBeEmpty = true, Hint = "để trống nếu chưa biết" };
    private readonly ExtraItem? before;

    /// <param name="usual">Names to pick with one press.</param>
    /// <param name="item">What to change, or null to add one.</param>
    public ExtraDialog(string title, IReadOnlyList<string> usual, ExtraItem? item = null, bool asksCost = false)
        : base(title, 500)
    {
        before = item;
        name.Hint = $"Ví dụ: {usual[0]}";
        List<Control> fields = [Ui.Row(6, [.. usual.Select(NameButton)]), Ui.Field("Ghi trên báo giá", name),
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
