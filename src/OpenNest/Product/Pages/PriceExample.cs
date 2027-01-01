#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product.Pages;

/// <summary>What a usual job costs with the prices as saved and with the ones being typed.</summary>
internal sealed class PriceExample(ShopSession session)
{
    public const string CostName = "Giá vốn";

    private const string Text = "CÀ PHÊ AN";
    private const double LetterHeight = 300;
    private const string SheetId = "thep-3";

    private static readonly LaserJob Job = new()
    {
        Items = [new LaserItem { Name = "Mặt bích 200 × 200, 4 lỗ", Shape = Flange(), MaterialId = SheetId,
            Quantity = 20 }],
        SheetCharge = SheetCharge.UsedArea,
    };

    private SignBuild? build;
    private FontChoice? font;

    public static string SignTitle => $"Biển \"{Text}\", chữ cao {LetterHeight:0} mm";
    public static string CuttingTitle => "Cắt 20 mặt bích 200 × 200, thép 3 mm";

    /// <summary>Every way of selling the sign, then its cost. An arrow shows what the typing changed.</summary>
    public IReadOnlyList<AmountRow> ForSign(PriceBook edited, string constructionId, CustomerKind customer)
    {
        var sign = BuildOf(constructionId);
        if (sign is null)
            return [new AmountRow("Máy chưa có font tiếng Việt để tính thử.", "")];
        var before = SignPricer.Estimate(sign, [], session.Prices, customer);
        var after = SignPricer.Estimate(sign, [], edited, customer);
        var rows = after.Prices.Select(price => new AmountRow(price.Name,
            Change(before.Prices.FirstOrDefault(old => old.Method == price.Method)?.AmountVnd, price.AmountVnd))
        {
            Color = price.Verdict == PriceVerdict.Loss ? Theme.Problem : Theme.Text,
        });
        return [.. rows, new AmountRow(CostName,
            Change(before.Cost.TotalVnd, after.Cost.TotalVnd)) { StartsGroup = true, Color = Theme.Muted }];
    }

    public IReadOnlyList<AmountRow> ForCutting(PriceBook edited)
    {
        var before = QuoteOf(session.Prices);
        var after = QuoteOf(edited);
        return
        [
            .. after.Lines.Select((line, i) => new AmountRow(line.Description,
                Change(before.Lines.ElementAtOrDefault(i)?.AmountVnd, line.AmountVnd))),
            new AmountRow("Trước thuế", Change(before.BeforeTaxVnd, after.BeforeTaxVnd)) { IsTotal = true,
                StartsGroup = true },
        ];
    }

    private static Quote QuoteOf(PriceBook prices) =>
        QuoteBuilder.ForLaser(LaserPricer.Estimate(Job, [], prices), [], prices);

    private static string Change(long? before, long after) => before is null || before == after
        ? VietnameseMoney.Format(after)
        : $"{MoneyText.Format(before.Value)} → {VietnameseMoney.Format(after)}";

    private SignBuild? BuildOf(string constructionId)
    {
        if (build?.Spec.Construction.Id == constructionId)
            return build;
        font ??= FindFont();
        if (font is null)
            return null;
        var construction = SignConstructions.Defaults(session.Prices).First(kind => kind.Id == constructionId);
        var spec = new SignSpec
        {
            Construction = construction,
            Lines = [new SignLine { Text = Text, CapHeightMm = LetterHeight, Font = font }],
            Panel = construction.IsPanel ? new PanelSpec(2600, 600, "alu-3") : null,
        };
        return build = session.DraftSign(spec, new Customer()).Build;
    }

    /// <summary>A plain bold font, as most signs use, else the first that can write Vietnamese.</summary>
    private FontChoice? FindFont()
    {
        var fonts = session.Fonts.List().Where(item => item.Vietnamese == VietnameseSupport.FullUnicode).ToList();
        var usual = fonts.Where(item => item.Family == "Arial" && !item.IsItalic)
            .OrderByDescending(item => item.Weight);
        return (usual.FirstOrDefault() ?? fonts.FirstOrDefault(item => item.Weight >= 700)
            ?? fonts.FirstOrDefault())?.ToChoice();
    }

    private static Region Flange() => new[] { (40.0, 40.0), (160.0, 40.0), (160.0, 160.0), (40.0, 160.0) }
        .Aggregate(Region.Rectangle(0, 0, 200, 200),
            (plate, at) => plate.Subtract(Region.Circle(at.Item1, at.Item2, 7)));
}
