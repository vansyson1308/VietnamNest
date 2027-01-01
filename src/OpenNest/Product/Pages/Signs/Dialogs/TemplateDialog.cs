#nullable enable
using System;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Widgets;
using VietnamNest.Shop.Documents;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Signs.Dialogs;

/// <summary>What the full-size install template is printed on, with how many sheets that takes.</summary>
internal sealed class TemplateDialog : ShopDialog
{
    private readonly SignBuild sign;
    private readonly SegmentBar paper = new("Máy in khổ lớn", "Ghép A3", "Ghép A4");
    private readonly ChoiceBox roll = new();
    private readonly Control rollField;
    private readonly CheckBox holes = new()
    {
        Text = "Đánh dấu chỗ khoan bắt chữ",
        Checked = true,
        AutoSize = true,
        Margin = new Padding(0),
    };
    private readonly Label count = Ui.Muted("");

    public TemplateDialog(SignBuild sign) : base("In dưỡng lắp 1:1")
    {
        this.sign = sign;
        roll.SetItems(TemplateSettings.RollWidths, width => $"Khổ {NumberText.Format(width, 0)} mm");
        roll.Select(new TemplateSettings().RollWidthMm);
        rollField = Ui.Field("Giấy cuộn", roll);
        SetContent(Ui.Stack(Theme.Space, Ui.Field("In bằng", paper), rollField, holes, count,
            Ui.Muted("In xong đo thước trên giấy, đúng 100 mm mới dán lên tường.")));
        AddConfirm("In dưỡng", IconKind.Print);
        AddCancel();
        paper.Picked += (_, _) => ShowCount();
        roll.Picked += (_, _) => ShowCount();
        ShowCount();
    }

    public TemplateSettings Settings => new()
    {
        Paper = paper.SelectedIndex switch { 1 => TemplatePaper.A3, 2 => TemplatePaper.A4, _ => TemplatePaper.Roll },
        RollWidthMm = (double)roll.SelectedValue!,
        ShowHoles = holes.Checked,
    };

    private void ShowCount()
    {
        rollField.Visible = paper.SelectedIndex == 0;
        try
        {
            count.Text = $"Hết {ShopDocuments.MeasureInstallTemplate(sign, Settings).SheetCount} tờ.";
        }
        catch (ArgumentException error)
        {
            count.Text = error.Message;
        }
    }
}
