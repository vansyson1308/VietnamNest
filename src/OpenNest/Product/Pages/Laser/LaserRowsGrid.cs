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
    private const string Picture = "picture";
    private const string NameColumn = "name";
    private const string Kind = "kind";
    private const string Thickness = "thickness";
    private const string Quantity = "quantity";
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
        AddText(Picture, "", 60);
        AddText(NameColumn, "Chi tiết", 170, 1);
        AddText(Kind, "Vật liệu", 126);
        AddText(Thickness, "Dày", 72, isRight: true);
        AddText(Quantity, "SL", 62, isRight: true);
        AddText("meters", "Mét cắt", 74, isRight: true);
        AddText("pierces", "Lỗ đột", 64, isRight: true);
        AddText("weight", "Nặng", 82, isRight: true);
        AddText("money", "Tiền cắt", 104, isRight: true);
        foreach (DataGridViewColumn column in Columns)
            column.ReadOnly = column.Name != Quantity;
        ((DataGridViewTextBoxColumn)Columns[Quantity]!).MaxInputLength = 8;
        AccessibleName = "Các chi tiết cần cắt";
    }

    /// <summary>A quantity was typed in a row.</summary>
    public event Action<string, int>? QuantityTyped;

    /// <summary>Something that is no quantity was typed.</summary>
    public event Action<string>? TypingRefused;

    /// <summary>Another set of rows is selected.</summary>
    public event EventHandler? Selected;

    /// <summary>A row was double-clicked, or Enter pressed on it.</summary>
    public event Action<LaserRowView>? Opened;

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
        Columns[Quantity]!.ReadOnly = isLocked;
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
        if (e.RowIndex < 0 || e.RowIndex >= rows.Count || e.Graphics is null || name is not (Picture or NameColumn))
        {
            base.OnCellPainting(e);
            return;
        }
        e.Paint(e.CellBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground
            | DataGridViewPaintParts.Border);
        if (name == Picture)
            DrawPicture(e.Graphics, e.CellBounds, rows[e.RowIndex]);
        else
            DrawName(e.Graphics, e.CellBounds, rows[e.RowIndex]);
        e.Handled = true;
    }

    protected override void OnCellToolTipTextNeeded(DataGridViewCellToolTipTextNeededEventArgs e)
    {
        base.OnCellToolTipTextNeeded(e);
        if (e.RowIndex >= 0 && e.RowIndex < rows.Count)
            e.ToolTipText = rows[e.RowIndex].Problem;
    }

    protected override void OnCellDoubleClick(DataGridViewCellEventArgs e)
    {
        base.OnCellDoubleClick(e);
        if (e.RowIndex >= 0 && e.RowIndex < rows.Count && Columns[e.ColumnIndex].Name != Quantity)
            Opened?.Invoke(rows[e.RowIndex]);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Delete)
            DeletePressed?.Invoke(this, EventArgs.Empty);
        else if (e.KeyCode == Keys.Enter && SelectedItems is [var only, ..])
            Opened?.Invoke(only);
        else
        {
            base.OnKeyDown(e);
            return;
        }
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
            Kind => row.Kind ?? row.MaterialId ?? "Chọn",
            Thickness => row.ThicknessMm is { } thickness ? $"{PriceText.Number(thickness)} mm" : "Chọn",
            Quantity => row.Quantity.ToString(CultureInfo.InvariantCulture),
            "meters" => PriceText.Number(view.CutMeters),
            "pierces" => view.Pierces.ToString(CultureInfo.InvariantCulture),
            "weight" => view.WeightKg > 0 ? $"{PriceText.Number(view.WeightKg, view.WeightKg < 10 ? 2 : 1)} kg" : "",
            "money" => view.CuttingVnd is { } money ? MoneyText.Format(money) : "",
            _ => "",
        };

    /// <summary>Yellow for what the app guessed, red for what is missing; null for the usual color.</summary>
    private static Color? BackOf(LaserRowView view, string column)
    {
        if (view.Row is not { } row)
            return view.State == RowState.Unreadable ? Theme.ProblemSoft : null;
        var isMaterial = column is Kind or Thickness;
        if (isMaterial && row.MaterialId is null && (column == Thickness || row.Kind is null))
            return Theme.ProblemSoft;
        return (isMaterial && row.MaterialIsGuess) || (column == Quantity && row.QuantityIsGuess)
            ? Theme.WarningSoft
            : null;
    }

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
        var box = new Rectangle(cell.X + 6, cell.Y + 6, cell.Width - 10, 22);
        TextRenderer.DrawText(graphics, view.Name, Theme.BodyBold, box, Theme.Text, Painting.OneLine);
        box.Offset(0, 21);
        TextRenderer.DrawText(graphics, note, Theme.Small, box, color, Painting.OneLine);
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
