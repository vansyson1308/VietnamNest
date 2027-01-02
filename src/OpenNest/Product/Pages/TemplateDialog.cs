#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Documents;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages;

/// <summary>Which sign to print at full size, and on what paper.</summary>
internal sealed class TemplateDialog : ShopDialog
{
    private readonly ChoiceBox sign = new();
    private readonly ChoiceBox paper = new();
    private readonly System.Windows.Forms.Label count = Ui.Muted(" ");
    private readonly ShopButton print;

    protected internal override string HelpTopic => ShopHelp.Template;

    public TemplateDialog(IReadOnlyList<SignBuild> signs) : base("Dưỡng lắp tỉ lệ 1:1")
    {
        sign.SetItems(signs, build => QuoteBuilder.NameOf(build.Spec) is { Length: > 0 } name ? name : "Biển chữ");
        sign.SelectedIndex = 0;
        paper.SetItems(Papers(), PaperName);
        paper.SelectedIndex = 1;
        sign.Picked += (_, _) => CountSheets();
        paper.Picked += (_, _) => CountSheets();
        SetContent(Ui.Stack(Theme.Space,
            Ui.Text("In ra, dán lên tường rồi khoan đúng tâm lỗ. Đo thước 100 mm trên giấy trước khi dán."),
            Ui.Field("Biển", sign), Ui.Field("Giấy in", paper), count));
        print = AddConfirm("Tạo dưỡng", IconKind.Print);
        AddCancel();
        CountSheets();
    }

    public SignBuild Sign => (SignBuild)sign.SelectedValue!;
    public TemplateSettings Settings => (TemplateSettings)paper.SelectedValue!;

    private static IEnumerable<TemplateSettings> Papers() => TemplateSettings.RollWidths
        .Select(width => new TemplateSettings { Paper = TemplatePaper.Roll, RollWidthMm = width })
        .Append(new TemplateSettings { Paper = TemplatePaper.A3 })
        .Append(new TemplateSettings { Paper = TemplatePaper.A4 });

    private static string PaperName(TemplateSettings settings) => settings.Paper switch
    {
        TemplatePaper.A3 => "Giấy A3, dán ghép",
        TemplatePaper.A4 => "Giấy A4, dán ghép",
        _ => $"Máy in cuộn, khổ {PriceText.Number(settings.RollWidthMm, 0)} mm",
    };

    private void CountSheets()
    {
        try
        {
            var size = ShopDocuments.MeasureInstallTemplate(Sign, Settings);
            count.Text = size.SheetCount == 1 ? "In ra 1 tờ."
                : $"In ra {size.SheetCount} tờ, dán ghép theo mã trên góc tờ.";
            print.Enabled = true;
        }
        catch (ArgumentException error)
        {
            count.Text = error.Message;
            print.Enabled = false;
        }
    }
}
