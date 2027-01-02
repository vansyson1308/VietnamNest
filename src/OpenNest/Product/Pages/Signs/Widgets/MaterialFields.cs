#nullable enable
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Model;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product.Pages.Signs.Widgets;

/// <summary>The front's sheet and color, and the LED module of a lit sign.</summary>
internal sealed class MaterialFields : StackGrid
{
    private readonly SignDesk desk;
    private readonly ShopSession session;
    private readonly Label frontLabel = Ui.Muted("Mặt chữ");
    private readonly ChoiceBox front = new();
    private readonly ColorPicker color = new();
    private readonly Control leds;
    private readonly ChoiceBox module = new();

    public MaterialFields(SignDesk desk, ShopSession session)
    {
        (this.desk, this.session) = (desk, session);
        front.AccessibleName = "Vật liệu mặt chữ";
        leds = Ui.Field("Module LED", module);
        Fill(Theme.Gap, Ui.Stack(4, frontLabel, front), color, leds);
        front.Picked += (_, _) => PickFront();
        color.Picked += name => desk.Edit(input => input.WithSpec(spec => spec with { FaceColor = name }));
        module.Picked += (_, _) =>
        {
            var id = ((LedModule)module.SelectedValue!).Id;
            desk.Edit(input => input.WithSpec(spec => spec with { LedModuleId = id }));
        };
    }

    public void ShowItem()
    {
        var (spec, prices) = (desk.Input.Item.Spec, session.Prices);
        var layer = MaterialChoices.FrontOf(spec.Construction);
        frontLabel.Text = layer is null ? "Mặt chữ" : MaterialChoices.NameOf(layer.Role);
        if (layer is not null)
        {
            front.SetItems(MaterialChoices.For(spec.Construction, layer, prices), material => material.Name);
            front.Select(prices.Material(layer.MaterialId));
        }
        color.Visible = MaterialChoices.TakesColor(MaterialChoices.ColoredSheetOf(spec.Construction, prices));
        color.Show(spec.FaceColor);
        leds.Visible = spec.Construction.Lighting != Lighting.None;
        module.SetItems(prices.LedModules, item => item.Name);
        module.Select(prices.LedModules.FirstOrDefault(item => item.Id == spec.LedModuleId)
            ?? prices.LedModules.FirstOrDefault());
    }

    private void PickFront()
    {
        var material = (SheetMaterial)front.SelectedValue!;
        desk.Edit(input => input.WithSpec(spec =>
        {
            var role = MaterialChoices.FrontOf(spec.Construction)!.Role;
            var changed = MaterialChoices.WithMaterial(spec.Construction, role, material.Id);
            var colored = MaterialChoices.ColoredSheetOf(changed, session.Prices);
            return spec with
            {
                Construction = changed,
                FaceColor = MaterialChoices.ColorFor(colored, spec.FaceColor),
                Panel = role == LayerRole.Panel && spec.Panel is { } panel
                    ? panel with { MaterialId = material.Id }
                    : spec.Panel,
            };
        }));
    }
}
