#nullable enable
using System;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Model;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product.Pages.Signs.Widgets;

/// <summary>Settings most signs never need. An empty number means "the usual".</summary>
internal sealed class AdvancedFields : StackGrid
{
    private const string Usual = "tự tính";

    private readonly SignDesk desk;
    private readonly ShopSession session;
    private readonly NumberBox spacing = new("mm", -200, 2000, 1);
    private readonly NumberBox gap = new("mm", -500, 5000, 1);
    private readonly SegmentBar align = new("Trái", "Giữa", "Phải");
    private readonly Control linesRow;
    private readonly ChoiceBox sides = new();
    private readonly NumberBox depth = new("mm", 10, 800, 1) { MayBeEmpty = true, Hint = Usual };
    private readonly Control sidesRow;
    private readonly ChoiceBox back = new();
    private readonly Control backRow;
    private readonly NumberBox pitch = new("mm", 20, 400, 0) { MayBeEmpty = true, Hint = Usual };
    private readonly ChoiceBox power = new();
    private readonly Control lightRow;
    private readonly NumberBox partGap = new("mm", 0, 100, 1) { MayBeEmpty = true, Hint = Usual };
    private readonly NumberBox edge = new("mm", 0, 200, 1) { MayBeEmpty = true, Hint = Usual };
    private readonly CheckBox useOffcuts = new()
    {
        Text = "Dùng tấm thừa trong kho trước",
        Checked = true,
        AutoSize = true,
        Margin = new Padding(0),
    };

    public AdvancedFields(SignDesk desk, ShopSession session)
    {
        (this.desk, this.session) = (desk, session);
        linesRow = Ui.Stack(Theme.Gap, Ui.Columns(Theme.Gap, [1, 1], Ui.Field("Giãn giữa các chữ", spacing),
            Ui.Field("Cách dòng dưới", gap)), Ui.Field("Canh các dòng", align));
        sidesRow = Ui.Stack(Theme.Gap, Ui.Field("Thành chữ", sides), Ui.Field("Thành cao", depth));
        backRow = Ui.Field("Đáy hoặc lõi chữ", back);
        lightRow = Ui.Columns(Theme.Gap, [1, 1], Ui.Field("Bước LED", pitch), Ui.Field("Bộ nguồn", power));
        var layout = Ui.Stack(Theme.Gap, Ui.Columns(Theme.Gap, [1, 1], Ui.Field("Khe giữa chi tiết", partGap),
            Ui.Field("Chừa mép tấm", edge)), useOffcuts);
        Fill(Theme.Space, linesRow, sidesRow, backRow, lightRow, Ui.Section("Khi xếp tấm"), layout);
        Listen();
    }

    public LayoutOptions LayoutOptions => new()
    {
        UseOffcuts = useOffcuts.Checked,
        PartGapMm = partGap.Value,
        EdgeMarginMm = edge.Value,
    };

    public void ShowItem()
    {
        var (spec, prices) = (desk.Input.Item.Spec, session.Prices);
        var construction = spec.Construction;
        linesRow.Visible = spec.Artwork is null;
        if (spec.Lines is [var first, ..])
        {
            Put(spacing, first.LetterSpacingMm);
            Put(gap, first.GapBelowMm);
            align.SelectedIndex = (int)first.Align;
        }
        sidesRow.Visible = construction.ReturnMaterialId is not null;
        sides.SetItems(prices.Returns, item => item.Name);
        sides.Select(prices.Returns.FirstOrDefault(item => item.Id == construction.ReturnMaterialId));
        Put(depth, spec.ReturnDepthMm > 0 ? spec.ReturnDepthMm : null);
        var layer = BackOf(construction);
        backRow.Visible = layer is not null;
        if (layer is not null)
        {
            back.SetItems(MaterialChoices.For(construction, layer, prices), item => item.Name);
            back.Select(prices.Material(layer.MaterialId));
        }
        lightRow.Visible = construction.Lighting != Lighting.None;
        Put(pitch, spec.LedPitchMm > 0 ? spec.LedPitchMm : null);
        power.SetItems(prices.PowerSupplies.Select(item => item.Id).Prepend(""), NameOfPower);
        power.Select(spec.PowerSupplyId ?? "");
    }

    private static SignLayer? BackOf(SignConstruction construction) => construction.Layers.FirstOrDefault(layer =>
        layer.Role is LayerRole.Back or LayerRole.Core or LayerRole.Diffuser);

    private static void Put(NumberBox box, double? value)
    {
        if (box.Value != value && (!box.Input.Focused || box.Value is not null))
            box.Value = value;
    }

    private string NameOfPower(string id) =>
        session.Prices.PowerSupplies.FirstOrDefault(item => item.Id == id)?.Name ?? "Tự chọn";

    private void Listen()
    {
        spacing.ValueChanged += (_, _) =>
            EditLines(spacing, (line, mm) => line with { LetterSpacingMm = mm }, "spacing");
        gap.ValueChanged += (_, _) => EditLines(gap, (line, mm) => line with { GapBelowMm = mm }, "gap");
        align.Picked += (_, _) => desk.Edit(input => input.WithSpec(spec => spec with
        {
            Lines = spec.Lines.Select(line => line with { Align = (TextAlign)align.SelectedIndex }).ToList(),
        }));
        sides.Picked += (_, _) =>
        {
            var id = ((ReturnMaterial)sides.SelectedValue!).Id;
            EditSpec(spec => spec with
            {
                Construction = MaterialChoices.WithSides(spec.Construction, id, session.Prices),
            });
        };
        back.Picked += (_, _) =>
        {
            var id = ((SheetMaterial)back.SelectedValue!).Id;
            EditSpec(spec =>
            {
                var changed = MaterialChoices.WithMaterial(spec.Construction, BackOf(spec.Construction)!.Role, id);
                var colored = MaterialChoices.ColoredSheetOf(changed, session.Prices);
                return spec with
                {
                    Construction = changed,
                    FaceColor = MaterialChoices.ColorFor(colored, spec.FaceColor),
                };
            });
        };
        depth.ValueChanged += (_, _) => EditNumber(depth, (spec, mm) => spec with { ReturnDepthMm = mm }, "depth");
        pitch.ValueChanged += (_, _) => EditNumber(pitch, (spec, mm) => spec with { LedPitchMm = mm }, "pitch");
        power.Picked += (_, _) =>
        {
            var id = (string)power.SelectedValue!;
            EditSpec(spec => spec with { PowerSupplyId = id.Length > 0 ? id : null });
        };
    }

    private void EditSpec(Func<SignSpec, SignSpec> change, string? field = null) =>
        desk.Edit(input => input.WithSpec(change), field);

    /// <summary>Zero stands for "the usual" in the saved sign.</summary>
    private void EditNumber(NumberBox box, Func<SignSpec, double, SignSpec> change, string field)
    {
        if (box.IsValid)
            EditSpec(spec => change(spec, box.Value ?? 0), field);
    }

    private void EditLines(NumberBox box, Func<SignLine, double, SignLine> change, string field)
    {
        if (box.Value is { } mm)
            EditSpec(spec => spec with { Lines = spec.Lines.Select(line => change(line, mm)).ToList() }, field);
    }
}
