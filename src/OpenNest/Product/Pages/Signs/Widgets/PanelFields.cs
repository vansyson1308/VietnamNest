#nullable enable
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Model;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product.Pages.Signs.Widgets;

/// <summary>
/// The background: a tick and a size for letters standing on one, only a size when the letters are cut
/// out of it. A size left empty is worked out from the letters.
/// </summary>
internal sealed class PanelFields : StackGrid
{
    private const string UsualMaterial = "alu-trong-nha-3";

    private readonly SignDesk desk;
    private readonly ShopSession session;
    private readonly CheckBox has = new()
    {
        Text = "Có tấm nền phía sau chữ",
        AutoSize = true,
        Margin = new Padding(0),
    };
    private readonly TableLayoutPanel size;
    private readonly NumberBox width = new("mm", 50, 50_000, 0) { MayBeEmpty = true };
    private readonly NumberBox height = new("mm", 50, 20_000, 0) { MayBeEmpty = true };
    private readonly ChoiceBox material = new() { AccessibleName = "Vật liệu tấm nền" };

    public PanelFields(SignDesk desk, ShopSession session)
    {
        (this.desk, this.session) = (desk, session);
        size = Ui.Columns(Theme.Gap, [1, 1], Ui.Field("Nền ngang", width), Ui.Field("Nền cao", height));
        Fill(Theme.Gap, has, size, material);
        has.Click += (_, _) => Toggle();
        width.ValueChanged += (_, _) => Resize("panel-width");
        height.ValueChanged += (_, _) => Resize("panel-height");
        material.Picked += (_, _) =>
        {
            var id = ((SheetMaterial)material.SelectedValue!).Id;
            desk.Edit(input => input.WithSpec(spec => spec with { Panel = spec.Panel! with { MaterialId = id } }));
        };
    }

    public void ShowItem()
    {
        var spec = desk.Input.Item.Spec;
        var isCutOut = spec.Construction.IsPanel;
        has.Visible = !isCutOut;
        has.Checked = spec.Panel is not null;
        size.Visible = isCutOut || spec.Panel is not null;
        material.Visible = !isCutOut && spec.Panel is not null;
        var usual = Usual();
        width.Hint = usual is null ? "tự tính" : PriceText.Number(usual.WidthMm, 0);
        height.Hint = usual is null ? "tự tính" : PriceText.Number(usual.HeightMm, 0);
        Put(width, spec.Panel?.WidthMm);
        Put(height, spec.Panel?.HeightMm);
        if (spec.Panel is not { } panel || isCutOut)
            return;
        material.SetItems(MaterialChoices.ForPanel(session.Prices), item => item.Name);
        material.Select(session.Prices.Material(panel.MaterialId));
    }

    private static void Put(NumberBox box, double? value)
    {
        if (box.Value != value && (!box.Input.Focused || box.Value is not null))
            box.Value = value;
    }

    private void Toggle()
    {
        var panel = has.Checked ? Usual() ?? new PanelSpec(1200, 600, UsualMaterial) : null;
        desk.Edit(input => input.WithSpec(spec => spec with { Panel = panel }));
    }

    /// <summary>Both sides together: one empty side is filled in with the usual size.</summary>
    private void Resize(string field)
    {
        if (!width.IsValid || !height.IsValid)
            return;
        var usual = Usual();
        var isCutOut = desk.Input.Item.Spec.Construction.IsPanel;
        var isEmpty = width.Value is null && height.Value is null;
        if (usual is null && (width.Value is null || height.Value is null))
            return;
        var id = desk.Input.Item.Spec.Panel?.MaterialId ?? usual?.MaterialId ?? UsualMaterial;
        var panel = isEmpty && isCutOut ? null
            : new PanelSpec(width.Value ?? usual!.WidthMm, height.Value ?? usual!.HeightMm, id);
        desk.Edit(input => input.WithSpec(spec => spec with { Panel = panel }), field);
    }

    private PanelSpec? Usual()
    {
        if (desk.Draft is not { Build.Artwork: { Glyphs.Count: > 0 } artwork })
            return null;
        var construction = desk.Input.Item.Spec.Construction;
        var id = construction.IsPanel ? MaterialChoices.FrontOf(construction)?.MaterialId ?? UsualMaterial
            : session.Prices.Material(UsualMaterial)?.Id
                ?? MaterialChoices.ForPanel(session.Prices).FirstOrDefault()?.Id ?? UsualMaterial;
        return SignBuilder.UsualPanel(artwork, id);
    }
}
