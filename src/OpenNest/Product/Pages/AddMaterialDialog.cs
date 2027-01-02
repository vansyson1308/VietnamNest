#nullable enable
using System;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages;

/// <summary>A sheet the price book does not have yet.</summary>
internal sealed class AddMaterialDialog : ShopDialog
{
    private readonly TextField name = new("Ví dụ: Mica sữa Đài Loan 3 mm");
    private readonly ChoiceBox family = new();
    private readonly NumberBox thickness = new("mm", 0.1, 100) { MayBeEmpty = true };
    private readonly NumberBox width = new("mm", 50, 10_000, 0);
    private readonly NumberBox length = new("mm", 50, 20_000, 0);
    private readonly MoneyBox price = new("đ một tấm") { MayBeEmpty = true };
    private readonly MoneyBox perKg = new("đ một kg") { MayBeEmpty = true };
    private readonly Label problem = Ui.Text("", Theme.Small, Theme.Problem);

    protected internal override string HelpTopic => ShopHelp.Prices;

    public AddMaterialDialog() : base("Loại tấm mới", 520)
    {
        family.SetItems(Enum.GetValues<MaterialFamily>(), PriceText.Name);
        family.SelectedIndex = 0;
        (width.Value, length.Value) = (1220, 2440);
        problem.Visible = false;
        SetContent(Ui.Stack(Theme.Space,
            Ui.Field("Tên tấm", name),
            Ui.Columns(Theme.Space, [1, 1], Ui.Field("Loại vật liệu", family), Ui.Field("Dày", thickness)),
            Ui.Columns(Theme.Space, [1, 1], Ui.Field("Khổ rộng", width), Ui.Field("Khổ dài", length)),
            Ui.Columns(Theme.Space, [1, 1], Ui.Field("Giá một tấm", price), Ui.Field("hoặc giá theo cân", perKg)),
            problem));
        AddConfirm("Thêm vào bảng giá", IconKind.Add);
        AddCancel();
    }

    public string MaterialName => name.Value;
    public MaterialFamily Family => (MaterialFamily)family.SelectedValue!;
    public double ThicknessMm => thickness.Value ?? 0;
    public SheetSize SheetSize => new(width.Value ?? 0, length.Value ?? 0, price.Value ?? 0);
    public long PricePerKg => perKg.Value ?? 0;

    protected override bool Confirm()
    {
        problem.Text = name.Value.Length == 0 ? "Đặt tên cho tấm."
            : thickness.Value is null ? "Gõ độ dày tấm."
            : width.Value is null || length.Value is null ? "Gõ khổ tấm."
            : price.Value is null or 0 && PricePerKg == 0 ? "Gõ giá một tấm hoặc giá theo cân."
            : "";
        problem.Visible = problem.Text.Length > 0;
        return problem.Text.Length == 0;
    }
}
