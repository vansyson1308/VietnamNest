#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages.Signs.Widgets;

/// <summary>Steps through the sheets of an order.</summary>
internal sealed class SheetBar : Panel
{
    private readonly ChoiceBox choice = new() { AccessibleName = "Tấm đang xem", Hint = "Chưa xếp tấm" };
    private IReadOnlyList<CutSheet> sheets = [];

    public SheetBar()
    {
        Padding = new Padding(0, 4, Theme.Gap, 0);
        choice.Dock = DockStyle.Fill;
        Controls.Add(choice);
        choice.Picked += (_, _) => Picked?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Picked;

    public int SelectedIndex => choice.SelectedIndex;
    public CutSheet? Selected => choice.SelectedIndex < 0 ? null : sheets[choice.SelectedIndex];

    public void Show(IReadOnlyList<CutSheet> shown, PriceBook prices)
    {
        if (sheets.SequenceEqual(shown))
            return;
        sheets = shown;
        var counts = shown.GroupBy(sheet => (sheet.Stock.MaterialId, sheet.Stock.Color))
            .ToDictionary(group => group.Key, group => group.Count());
        choice.SetItems(Enumerable.Range(0, shown.Count), i =>
        {
            var stock = shown[i].Stock;
            var name = SheetColors.NameOf(prices.Material(stock.MaterialId)?.Name ?? stock.MaterialId, stock.Color);
            var kind = stock.OffcutId is null ? "" : ", tấm thừa";
            return $"{name}, tấm {shown[i].Number}/{counts[(stock.MaterialId, stock.Color)]}{kind}, "
                + $"dùng {PriceText.Number(shown[i].Usage * 100, 0)}%";
        });
        choice.Enabled = shown.Count > 0;
        choice.SelectedIndex = shown.Count > 0 ? 0 : -1;
    }
}
