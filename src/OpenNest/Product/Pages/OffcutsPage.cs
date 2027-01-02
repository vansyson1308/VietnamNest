#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Storage;

namespace OpenNest.Product.Pages;

/// <summary>The leftover pieces on the shelf: what is there, where it lies, and its stickers.</summary>
internal sealed class OffcutsPage : ShopPage
{
    private readonly BackgroundRead read;
    private readonly BackgroundRead work;
    private readonly BackgroundRead printing;
    private readonly TextField search = new("Tìm mã tấm, vật liệu, kệ, số đơn") { Icon = IconKind.Search };
    private readonly ChoiceBox material = new() { Width = 260 };
    private readonly TabStrip view = new();
    private readonly ShopGrid list = new() { MultiSelect = true };
    private readonly Label total = Ui.Text(" ", Theme.BodyBold);
    private readonly QuietButton labels = new("In tem", IconKind.Print);
    private readonly QuietButton shelf = new("Đổi kệ", IconKind.Folder);
    private readonly QuietButton release = new("Nhả tấm", IconKind.Undo);
    private readonly QuietButton used = new("Đã dùng hoặc bỏ", IconKind.Check);
    private readonly QuietButton putBack = new("Trả lại kho", IconKind.Undo);

    private OffcutShelf pieces = new();

    public OffcutsPage(IShopHost host) : base(host, "Kho tấm thừa")
    {
        read = NewRead();
        work = NewRead();
        printing = NewRead();
        var add = new PrimaryButton("Thêm tấm thừa", IconKind.Add) { Margin = new Padding(0) };
        add.Click += (_, _) => Add();
        Actions.Controls.Add(add);
        BuildList();
        Arrange();
        Connect();
    }

    private bool ShowsUsed => view.SelectedIndex == 1;

    public override void OnShown() => Refill();

    public override bool HandleShortcut(Keys keys)
    {
        switch (keys)
        {
            case Keys.Control | Keys.F:
                search.Input.Focus();
                return true;
            case Keys.Control | Keys.N:
                Add();
                return true;
            case Keys.Control | Keys.P:
                PrintLabels();
                return true;
            default:
                return false;
        }
    }

    private void BuildList()
    {
        list.RowTemplate.Height = 56;
        list.Dock = DockStyle.Fill;
        list.AddPainted("picture", "Hình", 92, PaintPicture);
        list.AddText("code", "Mã", 84);
        list.AddText("material", "Vật liệu", 150, fill: 10);
        list.AddText("size", "Cỡ", 150);
        list.AddText("area", "Diện tích", 96, isRight: true);
        list.AddText("value", "Giá trị", 110, isRight: true);
        list.AddText("shelf", "Kệ", 140);
        list.AddText("state", "Tình trạng", 170);
    }

    private void Arrange()
    {
        view.SetNames(["Trong kho", "Đã dùng"]);
        var toolbar = Ui.Columns(Theme.Gap, [0, 1, 0], view, search, material);
        toolbar.Dock = DockStyle.Top;
        toolbar.Padding = new Padding(0, 0, 0, Theme.Space);
        var bottom = Ui.Columns(Theme.Gap, [1, 0, 0, 0, 0, 0], total, putBack, release, shelf, used, labels);
        bottom.Dock = DockStyle.Bottom;
        bottom.Padding = new Padding(0, Theme.Space, 0, 0);
        var card = new Card { Dock = DockStyle.Fill };
        card.Controls.Add(list);
        card.Controls.Add(bottom);
        card.Controls.Add(toolbar);
        toolbar.TabIndex = 0;
        list.TabIndex = 1;
        bottom.TabIndex = 2;
        Body.Controls.Add(card);
    }

    private void Connect()
    {
        search.AccessibleName = "Tìm tấm thừa";
        material.AccessibleName = "Vật liệu";
        search.ValueChanged += (_, _) => FillList();
        material.Picked += (_, _) => FillList();
        view.Picked += (_, _) => FillList();
        list.SelectionChanged += (_, _) => ShowChoices();
        list.RowActivated += (_, _) => ChangeShelf();
        labels.Click += (_, _) => PrintLabels();
        shelf.Click += (_, _) => ChangeShelf();
        used.Click += (_, _) => MarkUsed();
        release.Click += (_, _) => Release();
        putBack.Click += (_, _) => PutBack();
    }

    private void Refill() => read.Start(() => Session.Offcuts.Load(), loaded =>
    {
        if (loaded.Problem is { } problem)
            Ui.Tell(this, problem.Text);
        pieces = loaded.Value;
        var choices = ShelfList.Materials(pieces, Session.Prices)
            .Select(item => ((string?)item.Id, item.Name)).Prepend((null, "Mọi vật liệu")).ToList();
        material.SetItems(choices, item => item.Item2);
        if (material.SelectedIndex < 0)
            material.SelectedIndex = 0;
        FillList();
    });

    private void FillList()
    {
        var materialId = (((string?, string)?)material.SelectedValue)?.Item1;
        var shown = ShelfList.Pick(pieces, Session.Prices, materialId, search.Value, ShowsUsed);
        var selected = Selected().Select(item => item.Id).ToHashSet();
        list.EmptyText = pieces.Items.Count == 0
            ? "Kho chưa có tấm nào. Bấm Đã cắt ở một đơn để tấm thừa tự vào kho, hoặc bấm Thêm tấm thừa."
            : "Không có tấm nào khớp.";
        list.Rows.Clear();
        foreach (var piece in shown)
        {
            var item = piece.Offcut;
            list.AddRow(piece, "", item.Code, piece.Material, SizeText.Of(item.Shape),
                $"{PriceText.Number(item.Shape.Area / 1e6)} m²",
                piece.ValueVnd > 0 ? VietnameseMoney.Format(piece.ValueVnd) : "", item.Shelf, ShelfList.StateOf(item));
        }
        list.ClearSelection();
        foreach (DataGridViewRow row in list.Rows)
            row.Selected = selected.Contains(((ShelfPiece)row.Tag!).Offcut.Id);
        ShowChoices();
    }

    private void ShowChoices()
    {
        var chosen = Selected();
        labels.Enabled = chosen.Count > 0;
        shelf.Visible = used.Visible = !ShowsUsed;
        shelf.Enabled = used.Enabled = chosen.Count > 0;
        release.Visible = !ShowsUsed && chosen.Any(item => item.ReservedBy is not null);
        putBack.Visible = ShowsUsed;
        putBack.Enabled = chosen.Count > 0;
        var shown = list.Rows.Cast<DataGridViewRow>().Select(row => (ShelfPiece)row.Tag!).ToList();
        total.Text = chosen.Count > 0
            ? $"Đang chọn {chosen.Count} tấm"
            : $"{shown.Count} tấm, khoảng {VietnameseMoney.Format(shown.Sum(piece => piece.ValueVnd))}";
    }

    private List<Offcut> Selected() => list.SelectedRows.Cast<DataGridViewRow>().OrderBy(row => row.Index)
        .Select(row => ((ShelfPiece)row.Tag!).Offcut).ToList();

    private void Add()
    {
        using var dialog = new AddOffcutDialog(Session.Prices, (((string?, string)?)material.SelectedValue)?.Item1);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        var (materialId, shape, place, color) = (dialog.MaterialId, dialog.Shape!, dialog.Place, dialog.SheetColor);
        Change(() => Session.Offcuts.Add(materialId, shape, place, color),
            added =>
                Host.Toast($"Đã thêm tấm {added.Code}. Ghi mã này lên tấm.", "In tem", () => PrintLabels([added])));
    }

    private void ChangeShelf()
    {
        var chosen = Selected();
        if (chosen.Count == 0 || ShowsUsed)
            return;
        using var dialog = new ShelfDialog(chosen);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        var place = dialog.Place;
        ChangeEach(chosen, item => Session.Offcuts.MoveTo(item.Id, place), $"Đã đổi kệ {chosen.Count} tấm");
    }

    private void MarkUsed()
    {
        var chosen = Selected();
        Change(() =>
        {
            foreach (var item in chosen)
                Session.Offcuts.MarkUsed(item.Id);
            return chosen.Count;
        }, count => Host.Toast($"Đã lấy {count} tấm ra khỏi kho", "Hoàn tác",
            () => ChangeEach(chosen, item => Session.Offcuts.PutBack(item.Id), "Đã trả lại kho")));
    }

    private void Release()
    {
        var held = Selected().Where(item => item.ReservedBy is not null).ToList();
        if (Ui.Ask(this, $"Nhả {held.Count} tấm đang giữ cho đơn khác? Đơn đó phải xếp tấm lại.", "Nhả tấm"))
            ChangeEach(held, item => Session.Offcuts.Release(item.Id), $"Đã nhả {held.Count} tấm");
    }

    private void PutBack()
    {
        var chosen = Selected();
        ChangeEach(chosen, item => Session.Offcuts.PutBack(item.Id), $"Đã trả {chosen.Count} tấm lại kho");
    }

    private void ChangeEach(IReadOnlyList<Offcut> items, Action<Offcut> change, string done) => Change(() =>
    {
        foreach (var item in items)
            change(item);
        return true;
    }, _ => Host.Toast(done));

    private void Change<T>(Func<T> change, Action<T> done) => work.Start(change, result =>
    {
        done(result);
        Refill();
    }, error =>
    {
        Ui.Tell(this, error.Message);
        Refill();
    });

    private void PrintLabels() => PrintLabels(Selected());

    private void PrintLabels(IReadOnlyList<Offcut> items)
    {
        if (items.Count > 0)
            printing.Start(() => new OrderPrints(Session).WriteLabels(items), path => Launcher.Open(this, path));
    }

    private static void PaintPicture(Graphics graphics, Rectangle box, object? tag)
    {
        if (tag is not ShelfPiece piece)
            return;
        var isFree = piece.Offcut.UsedAt is null && piece.Offcut.ReservedBy is null;
        ShapePainter.DrawThumbnail(graphics, piece.Offcut.Shape, Rectangle.Inflate(box, -2, -8),
            isFree ? Theme.AccentSoft : Theme.Sunken, isFree ? Theme.Accent : Theme.Disabled);
    }
}
