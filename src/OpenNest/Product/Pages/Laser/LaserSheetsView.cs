#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.LaserQuotes;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using ShopRegion = VietnamNest.Shop.Shapes.Region;

namespace OpenNest.Product.Pages.Laser;

/// <summary>The sheets as they will be cut, one at a time, and which leftovers go back on the shelf.</summary>
internal sealed class LaserSheetsView : Panel
{
    private readonly LaserDesk desk;
    private readonly ChoiceBox sheets = new() { Hint = "Chưa xếp tấm", AccessibleName = "Tấm đang xem" };
    private readonly QuietButton previous = new("Trước");
    private readonly QuietButton next = new("Sau");
    private readonly ChoiceBox size = new() { Hint = "Khổ tấm", Width = 210, AccessibleName = "Khổ tấm để xếp" };
    private readonly ShapeView picture = new() { Dock = DockStyle.Fill, BackColor = Theme.Sunken };
    private readonly Label caption = Ui.Text("", Theme.Body, Theme.Muted);
    private readonly FlowLayoutPanel leftovers = new()
    {
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Margin = new Padding(0),
    };
    private JobLayoutKey shown;
    private PlacedPart? picked;

    public LaserSheetsView(LaserDesk desk)
    {
        this.desk = desk;
        var top = Ui.Columns(Theme.Gap, [1], sheets, previous, next, size);
        top.Dock = DockStyle.Top;
        top.Padding = new Padding(0, 0, 0, Theme.Gap + 4);
        var bottom = Ui.Stack(Theme.Gap, caption, leftovers);
        bottom.Dock = DockStyle.Bottom;
        bottom.Padding = new Padding(0, Theme.Gap + 4, 0, 0);
        Controls.Add(picture);
        Controls.Add(bottom);
        Controls.Add(top);
        (top.TabIndex, picture.TabIndex, bottom.TabIndex) = (0, 1, 2);

        sheets.Picked += (_, _) => ShowSheet();
        previous.Click += (_, _) => Step(-1);
        next.Click += (_, _) => Step(1);
        size.Picked += (_, _) => ChooseSize();
        picture.ShapeClicked += tag =>
        {
            picked = tag as PlacedPart;
            picture.SelectedTag = tag;
            ShowCaption();
        };
    }

    /// <summary>Another sheet size was chosen, so the sheets have to be laid out again.</summary>
    public event EventHandler? LayOutRequested;

    private CutSheet? Sheet => (sheets.SelectedValue as SheetItem)?.Sheet;

    public void ShowDesk()
    {
        var key = new JobLayoutKey(desk.Layout, desk.Materials);
        if (key != shown)
        {
            shown = key;
            var all = desk.Layout?.Plans.SelectMany(plan => plan.Sheets).ToList() ?? [];
            var at = sheets.SelectedIndex;
            sheets.SetItems(all.Select((sheet, i) => new SheetItem(sheet, TitleOf(sheet, i, all.Count))),
                item => item.Title);
            sheets.SelectedIndex = all.Count == 0 ? -1 : System.Math.Clamp(at, 0, all.Count - 1);
            ShowSheet();
        }
        foreach (Control control in leftovers.Controls)
            control.Enabled = !desk.View.IsLocked;
        size.Enabled = Sheet is not null && !desk.View.IsLocked;
    }

    private string TitleOf(CutSheet sheet, int index, int count)
    {
        var id = sheet.Stock.MaterialId;
        var name = desk.Materials.Of(desk.Materials.KindOf(id)).FirstOrDefault(known => known.Id == id)?.Name
            ?? sheet.Stock.Name;
        return $"Tấm {index + 1}/{count}: {name}, dùng {PriceText.Number(sheet.Usage * 100, 0)}%"
            + (sheet.Stock.OffcutId is null ? "" : ", tấm thừa");
    }

    private void Step(int by)
    {
        var to = sheets.SelectedIndex + by;
        if (to < 0 || to >= sheets.Count)
            return;
        sheets.SelectedIndex = to;
        ShowSheet();
    }

    private void ShowSheet()
    {
        previous.Enabled = sheets.SelectedIndex > 0;
        next.Enabled = sheets.SelectedIndex >= 0 && sheets.SelectedIndex < sheets.Count - 1;
        picked = null;
        picture.SelectedTag = null;
        picture.EmptyText = "Chưa xếp tấm. Bấm Xếp tấm ở bên phải.";
        picture.Show(Sheet is { } sheet ? ShapesOf(sheet) : [], keepView: false);
        ShowSizes();
        ShowLeftovers();
        ShowCaption();
    }

    private List<ViewShape> ShapesOf(CutSheet sheet)
    {
        var outline = sheet.Stock.Outline
            ?? ShopRegion.Rectangle(0, 0, sheet.Stock.LengthMm, sheet.Stock.WidthMm);
        var shapes = new List<ViewShape> { new() { Area = outline, Fill = Theme.Surface, Line = Theme.Muted } };
        shapes.AddRange(LeftoversOf(sheet).Select(leftover => new ViewShape
        {
            Area = leftover.OnSheet,
            Fill = desk.KeptOffcuts.Contains(leftover) ? Theme.GoodSoft : Theme.Surface,
            Line = Theme.Good,
        }));
        shapes.AddRange(sheet.Parts.Select(part => new ViewShape
        {
            Area = part.OnSheet(),
            Fill = Color.FromArgb(70, Theme.Accent),
            Line = Theme.Accent,
            Tag = part,
        }));
        return shapes;
    }

    private IEnumerable<OffcutProposal> LeftoversOf(CutSheet sheet) => desk.Layout?.Offcuts.Where(offcut =>
        offcut.MaterialId == sheet.Stock.MaterialId && offcut.SheetNumber == sheet.Number) ?? [];

    private void ShowCaption() => caption.Text = (Sheet, picked) switch
    {
        (null, _) => "",
        (_, { } part) => $"{part.Part.Name}: {PriceText.Number(part.Part.Shape.Width, 1)} × "
            + $"{PriceText.Number(part.Part.Shape.Height, 1)} mm",
        ({ } sheet, _) => $"{PriceText.Number(sheet.Stock.WidthMm)} × {PriceText.Number(sheet.Stock.LengthMm)} mm, "
            + $"{sheet.Parts.Count} chi tiết, cắt {PriceText.Number(sheet.CutLengthMm / 1000, 1)} m, "
            + $"{sheet.PierceCount} lỗ đột. Bấm vào chi tiết để xem tên.",
    };

    private void ShowSizes()
    {
        if (Sheet is not { } sheet)
        {
            size.SetItems(Array.Empty<SizeItem>(), item => item.Text);
            return;
        }
        var id = sheet.Stock.MaterialId;
        var material = desk.Materials.Of(desk.Materials.KindOf(id)).FirstOrDefault(known => known.Id == id);
        var choices = material?.Sizes.Select(known => new SizeItem(known)).ToList() ?? [];
        size.SetItems(choices.Prepend(new SizeItem(null)), item => item.Text);
        size.Select(new SizeItem(desk.Draft.SheetSizes.GetValueOrDefault(id)));
    }

    private void ChooseSize()
    {
        if (Sheet is not { } sheet)
            return;
        var sizes = new Dictionary<string, SheetSize>(desk.Draft.SheetSizes);
        sizes.Remove(sheet.Stock.MaterialId);
        if (size.SelectedValue is SizeItem { Size: { } chosen })
            sizes[sheet.Stock.MaterialId] = chosen;
        desk.Edit(draft => draft with { SheetSizes = sizes });
        LayOutRequested?.Invoke(this, EventArgs.Empty);
    }

    private void ShowLeftovers()
    {
        foreach (var old in leftovers.Controls.Cast<Control>().ToList())
            old.Dispose();
        var proposals = Sheet is { } sheet && desk.Draft.SheetCharge != SheetCharge.CustomerSupplied
            ? LeftoversOf(sheet).ToList()
            : [];
        foreach (var leftover in proposals)
        {
            var box = new CheckBox
            {
                Text = $"Cất kho tấm thừa {PriceText.Number(leftover.Shape.Width, 0)} × "
                    + $"{PriceText.Number(leftover.Shape.Height, 0)} mm{(leftover.IsRectangle ? "" : " (chữ L)")}, "
                    + $"trị giá {VietnameseMoney.Format(leftover.ValueVnd)}",
                AutoSize = true,
                Checked = desk.KeptOffcuts.Contains(leftover),
                Margin = new Padding(0, 0, Theme.Space, 4),
            };
            box.CheckedChanged += (_, _) => Keep(leftover, box.Checked);
            leftovers.Controls.Add(box);
        }
    }

    private void Keep(OffcutProposal leftover, bool keeps)
    {
        desk.KeepOffcuts(keeps
            ? [.. desk.KeptOffcuts, leftover]
            : desk.KeptOffcuts.Where(kept => kept != leftover).ToList());
        if (Sheet is { } sheet)
            picture.Show(ShapesOf(sheet));
    }

    private readonly record struct JobLayoutKey(object? Layout, object? Materials);

    private sealed record SheetItem(CutSheet Sheet, string Title);

    private sealed record SizeItem(SheetSize? Size)
    {
        public string Text => Size is null
            ? "Khổ nào lợi thì lấy"
            : $"{PriceText.Number(Size.WidthMm)} × {PriceText.Number(Size.LengthMm)} mm";
    }
}
