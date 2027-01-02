#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.LaserQuotes;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Laser;

/// <summary>The table of pieces with one bar that changes every selected line at once.</summary>
internal sealed class LaserRowsView : Panel
{
    private const int NoticesShown = 2;
    private const int NarrowBelow = 680;
    private const int KindWidth = 190;
    private const int NarrowKindWidth = 130;

    private readonly LaserDesk desk;
    private readonly IShopHost host;
    private readonly LaserRowsGrid grid = new() { Dock = DockStyle.Fill };
    private readonly Label chosen = Ui.Text("", Theme.BodyBold);
    private readonly ChoiceBox kind = new() { Hint = "Vật liệu", Width = KindWidth, AccessibleName = "Vật liệu" };
    private readonly ChoiceBox thickness = new() { Hint = "Dày", Width = 104, AccessibleName = "Độ dày" };
    private readonly NumberBox quantity = new("cái", 1, 100_000, 0) { MayBeEmpty = true, Width = 104 };
    private readonly QuietButton inspect = new("Soi file", IconKind.Search);
    private readonly IconButton remove = new(IconKind.Trash, "Bỏ các dòng đang chọn (Delete)");
    private readonly NoticeList notices = new() { Dock = DockStyle.Bottom };
    private readonly Panel belowGrid = new() { Dock = DockStyle.Bottom, Height = Theme.Space };
    private MaterialChoices? shownMaterials;

    public LaserRowsView(LaserDesk desk, IShopHost host)
    {
        this.desk = desk;
        this.host = host;
        chosen.AutoSize = false;
        chosen.Height = Theme.FieldHeight;
        chosen.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        quantity.AccessibleName = "Số lượng";
        quantity.Hint = "SL";

        var bar = Ui.Columns(Theme.Gap, [1], chosen, kind, thickness, quantity, inspect, remove);
        bar.Dock = DockStyle.Top;
        bar.Padding = new Padding(Theme.Space, 10, Theme.Gap, 10);
        var table = new Card { Dock = DockStyle.Fill, Padding = new Padding(1), Margin = new Padding(0) };
        table.Controls.Add(grid);
        table.Controls.Add(bar);
        (bar.TabIndex, grid.TabIndex) = (0, 1);
        Controls.Add(table);
        Controls.Add(belowGrid);
        Controls.Add(notices);

        grid.Selected += (_, _) => ShowSelection();
        grid.QuantityTyped += (id, count) => desk.SetQuantity([id], count);
        grid.TypingRefused += typed => host.Toast($"\"{typed}\" không phải số lượng. Gõ số từ 1 trở lên.");
        grid.RowActivated += (_, _) => InspectSelected();
        grid.DeletePressed += (_, _) => RemoveSelected();
        remove.Click += (_, _) => RemoveSelected();
        notices.NoticeClicked += _ => Ui.Tell(this, string.Join("\n\n", desk.View.Notices.Select(one => one.Text)));
        inspect.Click += (_, _) => InspectSelected();
        kind.Picked += (_, _) => desk.SetKind(SelectedRowIds(), kind.SelectedText);
        thickness.Picked += (_, _) => desk.SetThickness(SelectedRowIds(), (double)thickness.SelectedValue!);
        quantity.ValueChanged += (_, _) =>
        {
            if (quantity.Value is { } count)
                desk.SetQuantity(SelectedRowIds(), (int)count);
        };
    }

    /// <summary>The person wants to look closely at a file, named by its id.</summary>
    public event Action<string>? InspectRequested;

    public void ShowDesk()
    {
        var view = desk.View;
        if (shownMaterials != desk.Materials)
        {
            shownMaterials = desk.Materials;
            kind.SetItems(desk.Materials.Kinds, name => name);
        }
        grid.Show(view.Rows, view.IsLocked);
        ShowSelection();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        // On a 1024 screen the boxes need the room of the text before them; the table shows what is selected.
        var isNarrow = Width < NarrowBelow;
        chosen.Visible = !isNarrow;
        kind.Width = isNarrow ? NarrowKindWidth : KindWidth;
        grid.MakeNarrow(isNarrow);
        // Notices that wrap at the new width are higher than they were when their place was worked out.
        PerformLayout();
    }

    /// <summary>Selects the lines that still need something, so the next pick fills them all.</summary>
    public void SelectUnfinished()
    {
        var isAnyBlocked = desk.View.Rows.Any(row => row.State == RowState.Blocked);
        grid.SelectRows(row => isAnyBlocked ? row.State == RowState.Blocked : row.Row is { HasGuess: true });
        kind.Focus();
    }

    private List<string> SelectedRowIds() =>
        grid.SelectedItems.Where(item => item.Row is not null).Select(item => item.Id).ToList();

    private void ShowSelection()
    {
        var selected = grid.SelectedItems;
        var rows = selected.Select(item => item.Row).OfType<LaserRow>().ToList();
        var canEdit = rows.Count > 0 && !desk.View.IsLocked;
        chosen.Text = selected.Count switch
        {
            0 => "Chọn dòng để sửa",
            1 => "Sửa 1 dòng",
            _ => $"Sửa {selected.Count} dòng",
        };
        kind.Enabled = canEdit;
        quantity.Enabled = canEdit;
        remove.Enabled = selected.Count > 0 && !desk.View.IsLocked;
        inspect.Enabled = selected.Count > 0;

        var sharedKind = Shared(rows.Select(row => row.Kind));
        kind.Select(sharedKind);
        thickness.Enabled = canEdit && sharedKind is not null;
        thickness.SetItems(desk.Materials.Of(sharedKind).Select(sheet => sheet.ThicknessMm),
            value => $"{PriceText.Number(value)} mm");
        thickness.Select(Shared(rows.Select(row => row.ThicknessMm)));
        if (!quantity.Input.Focused)
            quantity.Value = Shared(rows.Select(row => (double?)row.Quantity));
        ShowNotices(selected);
    }

    /// <summary>The table cuts long sentences off, so the line picked has its own in full here.</summary>
    private void ShowNotices(IReadOnlyList<LaserRowView> selected)
    {
        NoticeLevel? level = selected is [var only]
            ? only.State switch
            {
                RowState.Unreadable or RowState.Blocked => NoticeLevel.Problem,
                RowState.Doubtful => NoticeLevel.Warning,
                _ => null,
            }
            : null;
        var view = desk.View;
        notices.Show(level is { } worth
            ? [new Notice(worth, $"{selected[0].Name}: {selected[0].Problem}"), .. view.TopNotices(NoticesShown - 1)]
            : view.TopNotices(NoticesShown));
        belowGrid.Visible = notices.Notices.Count > 0;
    }

    private void InspectSelected()
    {
        if (grid.SelectedItems is [var first, ..])
            InspectRequested?.Invoke(first.File.Id);
    }

    private void RemoveSelected()
    {
        var ids = grid.SelectedItems.Select(item => item.Id).ToList();
        if (ids.Count == 0 || desk.View.IsLocked)
            return;
        desk.Remove(ids);
        host.Toast($"Đã bỏ {ids.Count} dòng.", "Hoàn tác", desk.Undo);
    }

    /// <summary>The value all of them have, or nothing.</summary>
    private static T? Shared<T>(IEnumerable<T?> values)
    {
        var different = values.Distinct().Take(2).ToList();
        return different.Count == 1 ? different[0] : default;
    }
}
