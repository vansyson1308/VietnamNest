#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.LaserQuotes;
using VietnamNest.Shop.Pricing;
using ShopRegion = VietnamNest.Shop.Shapes.Region;

namespace OpenNest.Product.Pages.Laser;

/// <summary>
/// The pieces to cut, one line each with its picture. Rows come from the view on demand, so hundreds of
/// files cost no more than the lines on screen.
/// </summary>
internal sealed class LaserRowsGrid : ShopGrid
{
    private const string Picture = "col-picture";
    private const string NameColumn = "col-name";
    private const string Material = "col-material";
    private const string QuantityColumn = "col-quantity";
    private const string PiercesColumn = "pierces";
    private const string WeightColumn = "weight";
    private const int PictureSize = 44;
    private const int MostPieces = 100_000;

    private readonly Dictionary<ShopRegion, Bitmap> pictures = [];
    private IReadOnlyList<LaserRowView> rows = [];
    private bool isFilling;

    public LaserRowsGrid()
    {
        VirtualMode = true;
        MultiSelect = true;
        ReadOnly = false;
        RowTemplate.Height = 54;
        // Together they fit beside the scroll bar on a screen 1366 wide.
        AddText(Picture, "", 56);
        AddText(NameColumn, "Chi tiết", 180, 1);
        AddText(Material, "Vật liệu", 118);
        AddText(QuantityColumn, "SL", 54, isRight: true);
        AddText("meters", "Mét cắt", 72, isRight: true);
        AddText(PiercesColumn, "Lỗ đột", 72, isRight: true);
        AddText(WeightColumn, "Nặng", 76, isRight: true);
        AddText("money", "Tiền cắt", 96, isRight: true);
        foreach (DataGridViewColumn column in Columns)
            column.ReadOnly = column.Name != QuantityColumn;
        ((DataGridViewTextBoxColumn)Columns[QuantityColumn]!).MaxInputLength = 8;
        AccessibleName = "Các chi tiết cần cắt";
    }

    /// <summary>Leaves out the columns a shop misses least, so the others fit a narrow screen.</summary>
    public void MakeNarrow(bool isNarrow)
    {
        if (Columns[WeightColumn]!.Visible != isNarrow)
            return;
        Columns[PiercesColumn]!.Visible = !isNarrow;
        Columns[WeightColumn]!.Visible = !isNarrow;
        FitColumns();
    }

    /// <summary>A quantity was typed in a row.</summary>
    public event Action<string, int>? QuantityTyped;

    /// <summary>Something that is no quantity was typed.</summary>
    public event Action<string>? TypingRefused;

    /// <summary>Another set of rows is selected.</summary>
    public event EventHandler? Selected;

    public event EventHandler? DeletePressed;

    public IReadOnlyList<LaserRowView> SelectedItems => SelectedRows.Cast<DataGridViewRow>()
        .Where(row => row.Index >= 0 && row.Index < rows.Count)
        .OrderBy(row => row.Index).Select(row => rows[row.Index]).ToList();

    public void Show(IReadOnlyList<LaserRowView> shown, bool isLocked)
    {
        var chosen = SelectedItems.Select(row => row.Id).ToHashSet();
        var sameRows = shown.Count == rows.Count && shown.Zip(rows).All(pair => pair.First.Id == pair.Second.Id);
        isFilling = true;
        if (IsCurrentCellInEditMode)
            CancelEdit();
        rows = shown;
        Columns[QuantityColumn]!.ReadOnly = isLocked;
        if (!sameRows)
        {
            RowCount = shown.Count;
            SelectRows(row => chosen.Contains(row.Id));
            ForgetPictures();
        }
        isFilling = false;
        Invalidate();
        if (!sameRows)
            Selected?.Invoke(this, EventArgs.Empty);
    }

    public void SelectRows(Func<LaserRowView, bool> isWanted)
    {
        var before = isFilling;
        isFilling = true;
        ClearSelection();
        for (var i = 0; i < rows.Count; i++)
        {
            if (isWanted(rows[i]))
                Rows[i].Selected = true;
        }
        isFilling = before;
        if (!isFilling)
            Selected?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnSelectionChanged(EventArgs e)
    {
        base.OnSelectionChanged(e);
        if (!isFilling)
            Selected?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnCellValueNeeded(DataGridViewCellValueEventArgs e)
    {
        base.OnCellValueNeeded(e);
        if (e.RowIndex >= 0 && e.RowIndex < rows.Count)
            e.Value = TextOf(rows[e.RowIndex], Columns[e.ColumnIndex].Name);
    }

    protected override void OnCellValuePushed(DataGridViewCellValueEventArgs e)
    {
        base.OnCellValuePushed(e);
        if (e.RowIndex < 0 || e.RowIndex >= rows.Count)
            return;
        var typed = Convert.ToString(e.Value, CultureInfo.InvariantCulture)?.Trim() ?? "";
        var id = rows[e.RowIndex].Id;
        if (!int.TryParse(typed, NumberStyles.None, CultureInfo.InvariantCulture, out var quantity)
            || quantity is < 1 or > MostPieces)
        {
            TypingRefused?.Invoke(typed);
        }
        else
        {
            // The grid is still busy with the cell, and a change replaces its rows.
            BeginInvoke(() => QuantityTyped?.Invoke(id, quantity));
        }
    }

    protected override void OnCellBeginEdit(DataGridViewCellCancelEventArgs e)
    {
        base.OnCellBeginEdit(e);
        e.Cancel |= rows[e.RowIndex].Row is null;
    }

    protected override void OnCellFormatting(DataGridViewCellFormattingEventArgs e)
    {
        base.OnCellFormatting(e);
        if (e.RowIndex < 0 || e.RowIndex >= rows.Count || e.CellStyle is null)
            return;
        var back = BackOf(rows[e.RowIndex], Columns[e.ColumnIndex].Name);
        if (back is not { } color)
            return;
        e.CellStyle.BackColor = color;
        e.CellStyle.SelectionBackColor = color;
    }

    protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
    {
        var name = e.ColumnIndex < 0 ? "" : Columns[e.ColumnIndex].Name;
        if (e.RowIndex < 0 || e.RowIndex >= rows.Count || e.Graphics is null
            || name is not (Picture or NameColumn or Material))
        {
            base.OnCellPainting(e);
            return;
        }
        e.Paint(e.CellBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground
            | DataGridViewPaintParts.Border);
        var view = rows[e.RowIndex];
        if (name == Picture)
            DrawPicture(e.Graphics, e.CellBounds, view);
        else if (name == Material)
            DrawMaterial(e.Graphics, e.CellBounds, view);
        else if (view.Row is not null)
            DrawName(e.Graphics, e.CellBounds, view);
        e.Handled = true;
    }

    /// <summary>A file without pieces leaves its other cells empty, so what is wrong gets the whole line.</summary>
    protected override void OnRowPostPaint(DataGridViewRowPostPaintEventArgs e)
    {
        base.OnRowPostPaint(e);
        if (e.RowIndex >= rows.Count || rows[e.RowIndex] is not { Row: null } view)
            return;
        var name = GetColumnDisplayRectangle(Columns[NameColumn]!.Index, false);
        DrawName(e.Graphics, Rectangle.FromLTRB(name.Left, e.RowBounds.Top, ClientSize.Width, e.RowBounds.Bottom),
            view);
    }

    protected override void OnCellToolTipTextNeeded(DataGridViewCellToolTipTextNeededEventArgs e)
    {
        base.OnCellToolTipTextNeeded(e);
        if (e.RowIndex >= 0 && e.RowIndex < rows.Count)
            e.ToolTipText = rows[e.RowIndex].Problem;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Delete)
        {
            base.OnKeyDown(e);
            return;
        }
        DeletePressed?.Invoke(this, EventArgs.Empty);
        e.Handled = true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var picture in pictures.Values)
                picture.Dispose();
            pictures.Clear();
        }
        base.Dispose(disposing);
    }

    private static string TextOf(LaserRowView view, string column) => view.Row is not { } row
        ? ""
        : column switch
        {
            NameColumn => view.Name,
            Material => $"{KindOf(row)}, {ThicknessOf(row)}",
            QuantityColumn => row.Quantity.ToString(CultureInfo.InvariantCulture),
            "meters" => PriceText.Number(view.CutMeters),
            PiercesColumn => view.Pierces.ToString(CultureInfo.InvariantCulture),
            WeightColumn => WeightOf(view.WeightKg),
            "money" => view.CuttingVnd is { } money ? MoneyText.Format(money) : "",
            _ => "",
        };

    private static string WeightOf(double kg) => kg switch
    {
        <= 0 => "",
        < 0.001 => "dưới 1 g",
        < 0.1 => $"{PriceText.Number(kg * 1000, kg < 0.01 ? 1 : 0)} g",
        < 10 => $"{PriceText.Number(kg)} kg",
        _ => $"{PriceText.Number(kg, 1)} kg",
    };

    /// <summary>Yellow for what the app guessed, red for what is missing; null for the usual color.</summary>
    private static Color? BackOf(LaserRowView view, string column)
    {
        if (view.Row is not { } row)
            return view.State == RowState.Unreadable ? Theme.ProblemSoft : null;
        if (column == Material && row.MaterialId is null)
            return Theme.ProblemSoft;
        return (column == Material && row.MaterialIsGuess) || (column == QuantityColumn && row.QuantityIsGuess)
            ? Theme.WarningSoft
            : null;
    }

    private static string KindOf(LaserRow row) => row.Kind ?? row.MaterialId ?? "Chọn vật liệu";

    private static string ThicknessOf(LaserRow row) =>
        row.ThicknessMm is { } thickness ? $"{PriceText.Number(thickness)} mm" : "Chọn độ dày";

    private void DrawPicture(Graphics graphics, Rectangle cell, LaserRowView view)
    {
        var left = cell.X + (cell.Width - PictureSize) / 2;
        var top = cell.Y + (cell.Height - PictureSize) / 2;
        if (view.Row is { } row)
            graphics.DrawImageUnscaled(PictureOf(row.Shape), left, top);
        else if (view.State == RowState.Unreadable)
            Icons.Draw(graphics, IconKind.Problem, new RectangleF(left + 11, top + 11, 22, 22), Theme.Problem);
    }

    private static void DrawName(Graphics graphics, Rectangle cell, LaserRowView view)
    {
        var (note, color) = NoteOf(view);
        DrawLines(graphics, cell, (view.Name, Theme.BodyBold, Theme.Text), (note, Theme.Small, color));
    }

    private static void DrawMaterial(Graphics graphics, Rectangle cell, LaserRowView view)
    {
        if (view.Row is not { } row)
            return;
        DrawLines(graphics, cell,
            (KindOf(row), Theme.Body, row.Kind is null && row.MaterialId is null ? Theme.Problem : Theme.Text),
            (ThicknessOf(row), Theme.Small, row.ThicknessMm is null ? Theme.Problem : Theme.Text));
    }

    private static void DrawLines(Graphics graphics, Rectangle cell, (string Text, Font Font, Color Color) first,
        (string Text, Font Font, Color Color) second)
    {
        var box = new Rectangle(cell.X + 6, cell.Y + 6, cell.Width - 10, 22);
        TextRenderer.DrawText(graphics, first.Text, first.Font, box, first.Color, Painting.OneLine);
        box.Offset(0, 21);
        TextRenderer.DrawText(graphics, second.Text, second.Font, box, second.Color, Painting.OneLine);
    }

    private static (string Note, Color Color) NoteOf(LaserRowView view) => view.State switch
    {
        RowState.Unreadable or RowState.Blocked => (view.Problem, Theme.Problem),
        RowState.Doubtful => (view.Problem, Theme.Warning),
        RowState.Reading => (view.Problem, Theme.Muted),
        _ => (SizeOf(view.Row!.Shape), Theme.Muted),
    };

    private static string SizeOf(ShopRegion shape)
    {
        var measure = ShapeMeasure.Of(shape);
        return $"{PriceText.Number(measure.WidthMm, 1)} × {PriceText.Number(measure.HeightMm, 1)} mm";
    }

    private Bitmap PictureOf(ShopRegion shape)
    {
        if (pictures.TryGetValue(shape, out var known))
            return known;
        var picture = new Bitmap(PictureSize, PictureSize);
        using var graphics = Graphics.FromImage(picture);
        ShapePainter.DrawThumbnail(graphics, shape, new RectangleF(2, 2, PictureSize - 5, PictureSize - 5),
            Color.FromArgb(90, Theme.Accent), Theme.Accent);
        pictures.Add(shape, picture);
        return picture;
    }

    private void ForgetPictures()
    {
        var shown = rows.Select(row => row.Row?.Shape).OfType<ShopRegion>().ToHashSet();
        foreach (var gone in pictures.Keys.Where(shape => !shown.Contains(shape)).ToList())
        {
            pictures[gone].Dispose();
            pictures.Remove(gone);
        }
    }
}
