#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Model;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product.Pages.Signs.Widgets;

/// <summary>The left side: what the sign says and how it is built. Rare settings are folded away.</summary>
internal sealed class InputPanel : Panel
{
    private readonly SignDesk desk;
    private readonly ShopSession session;
    private readonly FontShelf shelf;
    private readonly TableLayoutPanel content;
    private readonly Label title = Ui.Section("Chữ trên biển");
    private readonly TableLayoutPanel lines = Ui.Stack(Theme.Gap);
    private readonly List<LineEditor> editors = [];
    private readonly LinkButton addLine = new("Thêm dòng", IconKind.Add);
    private readonly LinkButton importDrawing = new("Nhập logo", IconKind.Import);
    private readonly ArtworkEditor artwork = new();
    private readonly ConstructionPicker kinds = new();
    private readonly MaterialFields materials;
    private readonly PanelFields panel;
    private readonly NumberBox quantity = new("bộ", 1, 1000, 0)
    {
        Width = 110,
        ReturnsToLastGood = true,
        AccessibleName = "Số bộ giống nhau",
    };
    private readonly LinkButton more = new("Chỉnh kỹ hơn", IconKind.Right);
    private readonly AdvancedFields advanced;
    private Guid shownItem;

    public InputPanel(SignDesk desk, ShopSession session, FontShelf shelf)
    {
        (this.desk, this.session, this.shelf) = (desk, session, shelf);
        AutoScroll = true;
        BackColor = Theme.Surface;
        Padding = new Padding(Theme.Space, Theme.Space, Theme.Space, Theme.Space);
        materials = new MaterialFields(desk, session);
        panel = new PanelFields(desk, session);
        advanced = new AdvancedFields(desk, session) { Visible = false };
        var quantityRow = Ui.Columns(Theme.Gap, [1, 0], Ui.Text("Số bộ giống nhau"), quantity);
        content = Ui.Stack(Theme.Gap, title, lines, artwork,
            Ui.Row(0, addLine, importDrawing), Ui.Section("Kiểu chữ"), kinds, Ui.Section("Vật liệu"), materials, panel,
            quantityRow, more, advanced);
        content.Dock = DockStyle.Top;
        Controls.Add(content);
        addLine.Click += (_, _) => AddLine();
        importDrawing.Click += (_, _) => ImportClicked?.Invoke(this, EventArgs.Empty);
        artwork.HeightPicked += mm => desk.Edit(input => input.WithSpec(spec =>
            spec with { Artwork = ArtworkScale.To(spec.Artwork!, mm) }), "artwork");
        artwork.ReplaceClicked += (_, _) => ImportClicked?.Invoke(this, EventArgs.Empty);
        kinds.Picked += PickKind;
        quantity.ValueChanged += (_, _) =>
        {
            if (quantity.Value is { } count)
                desk.Edit(input => input.WithSpec(spec => spec with { Quantity = (int)count }), "quantity");
        };
        more.Click += (_, _) => ShowMore(!advanced.Visible);
    }

    /// <summary>The person wants to bring in a drawing file.</summary>
    public event EventHandler? ImportClicked;

    /// <summary>How sheets are to be laid out, from the folded part.</summary>
    public LayoutOptions LayoutOptions => advanced.LayoutOptions;

    public IReadOnlyList<LineEditor> Lines => editors;
    public ConstructionPicker Kinds => kinds;

    /// <summary>Shows the sign that is being edited.</summary>
    public void ShowItem()
    {
        var item = desk.Input.Item;
        var spec = item.Spec;
        var isDrawing = spec.Artwork is not null;
        SuspendLayout();
        content.SuspendLayout();
        ShowLines(item);
        lines.Visible = !isDrawing;
        addLine.Visible = importDrawing.Visible = !isDrawing;
        title.Text = isDrawing ? "Hình trên biển" : "Chữ trên biển";
        artwork.Visible = isDrawing;
        artwork.Show(spec.Artwork);
        kinds.Show(SignConstructions.Defaults(session.Prices), spec.Construction.Id);
        materials.ShowItem();
        panel.ShowItem();
        if (quantity.Value != spec.Quantity && (!quantity.Input.Focused || quantity.Value is not null))
            quantity.Value = spec.Quantity;
        advanced.ShowItem();
        content.ResumeLayout();
        ResumeLayout();
    }

    /// <summary>Puts the cursor where typing starts.</summary>
    public void FocusText()
    {
        if (editors.Count > 0 && lines.Visible)
            editors[0].TextBox.Focus();
    }

    public void ShowMore(bool isOpen)
    {
        advanced.Visible = isOpen;
        more.Icon = isOpen ? IconKind.Down : IconKind.Right;
    }

    private void ShowLines(SignItem item)
    {
        var typed = item.Spec.Lines;
        if (item.Key != shownItem || editors.Count != typed.Count)
            RebuildLines(typed.Count);
        shownItem = item.Key;
        for (var i = 0; i < typed.Count; i++)
            editors[i].Show(typed[i], typed.Count > 1);
    }

    private void RebuildLines(int count)
    {
        var old = lines.Controls.Cast<Control>().ToList();
        lines.Controls.Clear();
        lines.RowStyles.Clear();
        lines.RowCount = 0;
        old.ForEach(control => control.Dispose());
        editors.Clear();
        for (var i = 0; i < count; i++)
        {
            var index = i;
            var editor = new LineEditor(shelf, i + 1);
            editor.Edited += (change, box) =>
                desk.Edit(input => input.WithLine(index, change), box is null ? null : $"{box}{index}");
            editor.RemoveClicked += (_, _) => desk.Edit(input => input.WithSpec(spec =>
                spec with { Lines = spec.Lines.Where((_, at) => at != index).ToList() }));
            editors.Add(editor);
            Ui.AddRow(lines, editor, i == count - 1 ? 0 : Theme.Space);
        }
    }

    private void AddLine()
    {
        desk.Edit(input => input.WithSpec(spec =>
        {
            var last = spec.Lines.LastOrDefault() ?? new SignLine();
            return spec with { Lines = [.. spec.Lines, last with { Text = "" }] };
        }));
        editors.LastOrDefault()?.TextBox.Focus();
    }

    /// <summary>A kind brings its own materials. What was set by hand for the old kind no longer fits.</summary>
    private void PickKind(SignConstruction kind) => desk.Edit(input => input.WithSpec(spec => spec with
    {
        Construction = kind,
        ReturnDepthMm = 0,
        LedPitchMm = 0,
        FaceColor = MaterialChoices.ColorFor(FrontSheetOf(kind), ""),
        Panel = kind.IsPanel == spec.Construction.IsPanel ? spec.Panel : null,
    }));

    private SheetMaterial? FrontSheetOf(SignConstruction kind) =>
        session.Prices.Material(MaterialChoices.FrontOf(kind)?.MaterialId ?? "");
}
