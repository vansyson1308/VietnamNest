#nullable enable
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages.Signs.Dialogs;

/// <summary>What the sign costs the shop, line by line.</summary>
internal sealed class CostDialog : ShopDialog
{
    private const int RowHeight = 28;
    private const int MostRows = 15;

    protected internal override string HelpTopic => ShopHelp.Cost;

    public CostDialog(SignCost cost, bool isLaidOut) : base("Giá vốn", 680)
    {
        var grid = new ShopGrid { Margin = new Padding(0), ColumnHeadersHeight = 34 };
        grid.RowTemplate.Height = RowHeight;
        grid.AddText("name", "Khoản", 240, fill: 1);
        grid.AddText("quantity", "Số lượng", 130, isRight: true);
        grid.AddText("amount", "Tiền", 140, isRight: true);
        foreach (var line in cost.Lines.Where(line => line.AmountVnd != 0))
        {
            grid.Rows.Add(line.Name, $"{PriceText.Number(line.Quantity)} {line.Unit}",
                VietnameseMoney.Format(line.AmountVnd));
        }
        if (cost.OverheadVnd > 0)
        {
            grid.Rows.Add("Chi phí chung (mặt bằng, điện, hao mòn)",
                $"{PriceText.Number(cost.OverheadPercent)}% tiền công", VietnameseMoney.Format(cost.OverheadVnd));
        }
        grid.Height = 36 + System.Math.Min(MostRows, grid.Rows.Count) * RowHeight;
        grid.ClearSelection();
        var total = Ui.Columns(Theme.Gap, [1, 0], Ui.Text("Cộng", Theme.Section),
            Ui.Text(OnOneLine(VietnameseMoney.Format(cost.TotalVnd)), Theme.Section, Theme.Accent));
        var notices = new NoticeList();
        notices.Show(cost.Notices);
        SetContent(Ui.Stack(Theme.Space, Ui.Muted(isLaidOut
            ? "Tiền tấm tính theo các tấm đã xếp, đã trừ tấm thừa cất lại kho."
            : "Chưa xếp tấm nên tiền tấm là số ước theo diện tích. Xếp tấm để có số đúng."), grid, total, notices));
        CancelButton = AddConfirm("Đóng");
        Shown += (_, _) => grid.ClearSelection();
    }

    private static string OnOneLine(string amount) => amount.Replace(' ', '\u00A0');
}
