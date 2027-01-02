#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages.Signs.Dialogs;

/// <summary>Which leftovers go on the shelf now that the sheets are cut.</summary>
internal sealed class CutDoneDialog : ShopDialog
{
    private readonly List<(CheckBox Box, OffcutProposal Offcut)> offers;

    protected internal override string HelpTopic => ShopHelp.Offcuts;

    public CutDoneDialog(IReadOnlyList<OffcutProposal> proposals, PriceBook prices) : base("Đã cắt xong", 560)
    {
        offers = proposals.OrderByDescending(offcut => offcut.ValueVnd).Select(offcut => (new CheckBox
        {
            Text = Describe(offcut, prices),
            Checked = true,
            AutoSize = true,
            Margin = new Padding(0),
        }, offcut)).ToList();
        var text = offers.Count == 0
            ? "Đơn chuyển sang Đã cắt. Không có tấm thừa nào đủ lớn để cất."
            : "Đơn chuyển sang Đã cắt. Các tấm thừa này cất vào kho để đơn sau dùng trước. Bỏ dấu tấm nào không giữ.";
        var list = new Panel { AutoScroll = offers.Count > 10, Margin = new Padding(0) };
        var stack = Ui.Stack(Theme.Gap, [.. offers.Select(offer => offer.Box)]);
        stack.Dock = DockStyle.Top;
        list.Controls.Add(stack);
        list.Height = System.Math.Min(10, offers.Count) * (Theme.Body.Height + 14);
        SetContent(offers.Count == 0 ? Ui.Stack(0, Ui.Text(text)) : Ui.Stack(Theme.Space, Ui.Text(text), list));
        AddConfirm("Đã cắt xong", IconKind.Check);
        AddCancel("Chưa");
    }

    public IReadOnlyList<OffcutProposal> Kept =>
        offers.Where(offer => offer.Box.Checked).Select(offer => offer.Offcut).ToList();

    private static string Describe(OffcutProposal offcut, PriceBook prices)
    {
        var bounds = offcut.OnSheet.Bounds;
        var name = SheetColors.NameOf(prices.Material(offcut.MaterialId)?.Name ?? offcut.MaterialId, offcut.Color);
        var shape = offcut.IsRectangle ? "" : " (hình chữ L)";
        var worth = offcut.ValueVnd > 0 ? $", khoảng {VietnameseMoney.Format(offcut.ValueVnd)}" : "";
        return $"{name}, tấm {offcut.SheetNumber}: {PriceText.Number(bounds.Width, 0)} x "
            + $"{PriceText.Number(bounds.Height, 0)} mm{shape}{worth}";
    }
}
