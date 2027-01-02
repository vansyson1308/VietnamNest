#nullable enable
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Model;
using OpenNest.Product.Pages.Signs.Widgets;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using Region = VietnamNest.Shop.Shapes.Region;

namespace OpenNest.Product.Pages;

/// <summary>A leftover measured by hand: its material, its size, and the corner missing when it is an L.</summary>
internal sealed class AddOffcutDialog : ShopDialog
{
    private readonly ChoiceBox material = new() { Hint = "Chọn vật liệu" };
    private readonly ColorPicker color = new();
    private readonly TabStrip kind = new();
    private readonly NumberBox length = new("mm", 50, 10_000, 0) { MayBeEmpty = true };
    private readonly NumberBox width = new("mm", 50, 10_000, 0) { MayBeEmpty = true };
    private readonly NumberBox notchLength = new("mm", 10, 10_000, 0) { MayBeEmpty = true };
    private readonly NumberBox notchWidth = new("mm", 10, 10_000, 0) { MayBeEmpty = true };
    private readonly TextField place = new("Ví dụ: Kệ 2");
    private readonly Control colorField;
    private readonly PriceBook prices;
    private readonly TableLayoutPanel notch;
    private readonly ShapeView preview = new() { Height = 190, EmptyText = "Gõ cỡ tấm để xem hình", TabStop = false };
    private readonly Label problem = Ui.Text("", Theme.Small, Theme.Problem);

    public AddOffcutDialog(PriceBook prices, string? materialId) : base("Thêm tấm thừa", 560)
    {
        this.prices = prices;
        colorField = Ui.Field("Màu tấm", color);
        material.SetItems(prices.Materials.Select(item => item.Id), id => prices.Material(id)!.Name);
        material.Select(materialId);
        kind.SetNames(["Hình chữ nhật", "Hình chữ L"]);
        notch = Ui.Columns(Theme.Space, [1, 1], Ui.Field("Góc khuyết, dài", notchLength),
            Ui.Field("Góc khuyết, rộng", notchWidth));
        problem.Visible = false;
        SetContent(Ui.Stack(Theme.Space,
            Ui.Field("Vật liệu", material), colorField,
            Ui.Row(0, kind),
            Ui.Columns(Theme.Space, [1, 1], Ui.Field("Dài", length), Ui.Field("Rộng", width)),
            notch, preview, Ui.Field("Để ở kệ nào", place), problem));
        AddConfirm("Thêm vào kho", IconKind.Add);
        AddCancel();
        kind.Picked += (_, _) => ShowShape();
        material.Picked += (_, _) => ShowColors();
        color.Picked += name =>
        {
            SheetColor = name;
            problem.Visible = false;
        };
        foreach (var box in new[] { length, width, notchLength, notchWidth })
            box.ValueChanged += (_, _) => ShowShape();
        ShowColors();
        ShowShape();
    }

    /// <summary>The color of a sheet that comes in many; empty for any other.</summary>
    public string SheetColor { get; private set; } = "";

    public string MaterialId => (string)material.SelectedValue!;
    public Region? Shape { get; private set; }
    public string Place => place.Value;

    protected override bool Confirm()
    {
        problem.Text = material.SelectedValue is null ? "Chọn vật liệu của tấm."
            : NeedsColor && SheetColor.Length == 0 ? "Chọn màu của tấm."
            : Shape is not null ? ""
            : kind.SelectedIndex == 1 ? "Gõ đủ bốn cỡ. Góc khuyết phải nhỏ hơn tấm."
                : "Gõ chiều dài và chiều rộng tấm.";
        problem.Visible = problem.Text.Length > 0;
        return problem.Text.Length == 0;
    }

    private bool NeedsColor => material.SelectedValue is string id && SheetColors.IsAny(prices.Material(id));

    private void ShowColors()
    {
        problem.Visible = false;
        colorField.Visible = NeedsColor;
        SheetColor = "";
        color.Show("");
    }

    private void ShowShape()
    {
        var isL = kind.SelectedIndex == 1;
        notch.Visible = isL;
        problem.Visible = false;
        Shape = ShelfList.ShapeOf(length.Value, width.Value, isL, notchLength.Value, notchWidth.Value);
        preview.Show(Shape is null ? []
            : [new ViewShape { Area = Shape, Fill = Theme.AccentSoft, Line = Theme.Accent }], false);
    }
}

/// <summary>Where the chosen pieces lie now.</summary>
internal sealed class ShelfDialog : ShopDialog
{
    private readonly TextField place = new("Ví dụ: Kệ 2, ngăn dưới");

    public ShelfDialog(IReadOnlyList<Offcut> items) : base("Đổi kệ", 420)
    {
        place.Fill(items[0].Shelf);
        var codes = string.Join(", ", items.Take(5).Select(item => item.Code)) + (items.Count > 5 ? "..." : "");
        SetContent(Ui.Stack(Theme.Space, Ui.Text($"Để {codes} ở đâu?"), Ui.Field("Kệ", place)));
        AddConfirm("Lưu");
        AddCancel();
        Shown += (_, _) => place.Input.SelectAll();
    }

    public string Place => place.Value;
}
