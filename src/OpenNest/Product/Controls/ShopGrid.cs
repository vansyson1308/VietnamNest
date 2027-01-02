#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>A table with tall rows, no lines but thin ones between rows, and whole-row selection.</summary>
internal class ShopGrid : DataGridView
{
    private readonly Dictionary<string, Action<Graphics, Rectangle, object?>> painters = [];
    private readonly Dictionary<DataGridViewColumn, int> wanted = [];
    private string emptyText = "";

    /// <summary>How small a column of names may get on a narrow screen.</summary>
    private const double LeastOfName = 0.68;

    // The padding of the style, the margins the header cell adds on both sides, and its dividing line.
    private const int HeaderPadding = 17;
    private const int CellPadding = 14;
    private const int ChipPadding = 30;
    private const int RowsMeasured = 60;

    private bool isFitPending;

    public ShopGrid()
    {
        DoubleBuffered = true;
        AutoGenerateColumns = false;
        AllowUserToAddRows = false;
        AllowUserToDeleteRows = false;
        AllowUserToResizeRows = false;
        AllowUserToOrderColumns = false;
        RowHeadersVisible = false;
        MultiSelect = false;
        ReadOnly = true;
        SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        StandardTab = true;
        BorderStyle = BorderStyle.None;
        CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        GridColor = Theme.Sunken;
        BackgroundColor = Theme.Surface;
        EnableHeadersVisualStyles = false;
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        ColumnHeadersHeight = 38;
        RowTemplate.Height = 40;
        Font = Theme.Body;
        ShowCellToolTips = true;
        ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Theme.Surface,
            ForeColor = Theme.Muted,
            SelectionBackColor = Theme.Surface,
            SelectionForeColor = Theme.Muted,
            Font = Theme.Small,
            Alignment = DataGridViewContentAlignment.MiddleLeft,
            Padding = new Padding(6, 0, 6, 0),
            WrapMode = DataGridViewTriState.False,
        };
        DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            SelectionBackColor = Theme.AccentSoft,
            SelectionForeColor = Theme.Text,
            Padding = new Padding(6, 0, 6, 0),
        };
        DataError += (_, e) => e.ThrowException = false;
        CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
                RowActivated?.Invoke(this, EventArgs.Empty);
        };
    }

    /// <summary>A double click or Enter on the selected row.</summary>
    public event EventHandler? RowActivated;

    /// <summary>Shown in the middle while there are no rows: what to do to get some.</summary>
    public string EmptyText
    {
        get => emptyText;
        set
        {
            emptyText = value;
            Invalidate();
        }
    }

    /// <summary>
    /// A column with its own width, or sharing what is left when <paramref name="fill"/> is above zero.
    /// </summary>
    public DataGridViewTextBoxColumn AddText(string name, string header, int width, int fill = 0, bool isRight = false)
    {
        var column = new DataGridViewTextBoxColumn();
        Add(column, name, header, width, fill);
        if (isRight)
        {
            column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
        }
        return column;
    }

    /// <summary>
    /// A column drawn by the page from the row's tag. Give the cell a text too: it is what screen readers
    /// read.
    /// </summary>
    public DataGridViewTextBoxColumn AddPainted(string name, string header, int width,
        Action<Graphics, Rectangle, object?> paint, int fill = 0)
    {
        painters[name] = paint;
        return AddText(name, header, width, fill);
    }

    public void Add(DataGridViewColumn column, string name, string header, int width, int fill = 0)
    {
        column.Name = name;
        column.HeaderText = header;
        column.Width = width;
        column.MinimumWidth = System.Math.Min(width, 60);
        column.SortMode = DataGridViewColumnSortMode.NotSortable;
        column.Resizable = DataGridViewTriState.False;
        if (fill > 0)
        {
            column.MinimumWidth = width;
            column.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            column.FillWeight = fill;
        }
        wanted[column] = width;
        Columns.Add(column);
        FitColumns();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        FitColumns();
    }

    protected override void OnRowsAdded(DataGridViewRowsAddedEventArgs e)
    {
        base.OnRowsAdded(e);
        // Once for all the rows added together, and only where their texts decide anything.
        if (isFitPending || !IsHandleCreated || MissingWidth() <= 0)
            return;
        isFitPending = true;
        BeginInvoke(() =>
        {
            isFitPending = false;
            FitColumns();
        });
    }

    private IEnumerable<DataGridViewColumn> Sized => wanted is null
        ? []
        : Columns.Cast<DataGridViewColumn>().Where(column => column.Visible && wanted.ContainsKey(column));

    private int MissingWidth() =>
        Sized.Sum(column => wanted[column]) + SystemInformation.VerticalScrollBarWidth - ClientSize.Width;

    /// <summary>
    /// Makes columns narrower where they would not fit, so nobody has to scroll sideways: first the empty
    /// room beside numbers, then the names, which end in dots.
    /// </summary>
    protected void FitColumns()
    {
        // The base class sizes itself before the fields exist.
        if (wanted is null || wanted.Count == 0 || Width <= 0)
            return;
        foreach (var removed in wanted.Keys.Where(column => column.DataGridView is null).ToList())
            wanted.Remove(removed);
        var missing = MissingWidth();
        var names = Sized.Where(column => column.AutoSizeMode == DataGridViewAutoSizeColumnMode.Fill).ToList();
        missing = Shrink(Sized.Except(names).ToList(), missing > 0 ? NeededBy : _ => 0, missing);
        Shrink(names, column => (int)(wanted[column] * LeastOfName), missing);
    }

    /// <summary>Takes the missing width from these columns and returns what is still missing.</summary>
    private int Shrink(List<DataGridViewColumn> columns, Func<DataGridViewColumn, int> leastOf, int missing)
    {
        var spare = columns.ToDictionary(column => column,
            column => System.Math.Max(0, wanted[column] - leastOf(column)));
        var all = spare.Values.Sum();
        var taken = all == 0 ? 0 : System.Math.Clamp((double)missing / all, 0, 1);
        foreach (var (column, most) in spare)
        {
            var width = wanted[column] - (int)System.Math.Ceiling(most * taken);
            if (column.AutoSizeMode == DataGridViewAutoSizeColumnMode.Fill)
                column.MinimumWidth = width;
            else if (column.Width != width)
                (column.MinimumWidth, column.Width) = (System.Math.Min(width, 60), width);
        }
        return missing - (int)(all * taken);
    }

    /// <summary>What the header and the first rows of a column need; a picture keeps its size.</summary>
    private int NeededBy(DataGridViewColumn column)
    {
        var texts = Enumerable.Range(0, System.Math.Min(RowCount, RowsMeasured))
            .Select(row => this[column.Index, row].Value?.ToString() ?? "").ToList();
        if (column.HeaderText.Length == 0 || (texts.Count > 0 && texts.All(text => text.Length == 0)
                && painters.ContainsKey(column.Name)))
            return wanted[column];
        var padding = painters.ContainsKey(column.Name) ? ChipPadding : CellPadding;
        var widest = texts.Select(text => TextRenderer.MeasureText(text, Font).Width).DefaultIfEmpty().Max();
        return System.Math.Max(widest + padding,
            TextRenderer.MeasureText(column.HeaderText, Theme.Small).Width + HeaderPadding);
    }

    /// <summary>The object given to the selected row, or null.</summary>
    public object? SelectedTag => SelectedRows.Count == 0 ? null : SelectedRows[0].Tag;

    /// <summary>Selects the row with this tag, or the first one.</summary>
    public void SelectTag(object? tag)
    {
        if (Rows.Count == 0)
            return;
        var at = 0;
        for (var i = 0; i < Rows.Count; i++)
        {
            if (Equals(Rows[i].Tag, tag))
                at = i;
        }
        ClearSelection();
        Rows[at].Selected = true;
        CurrentCell = Rows[at].Cells[Columns.GetFirstColumn(DataGridViewElementStates.Visible)!.Index];
    }

    /// <summary>Adds a row that stands for an object. The object is there before any event about the row.</summary>
    public DataGridViewRow AddRow(object tag, params object?[] values)
    {
        var row = new DataGridViewRow { Tag = tag, Height = RowTemplate.Height };
        row.CreateCells(this, values);
        return Rows[Rows.Add(row)];
    }

    protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
    {
        base.OnCellPainting(e);
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Graphics is null
            || !painters.TryGetValue(Columns[e.ColumnIndex].Name, out var paint))
        {
            return;
        }
        e.PaintBackground(e.CellBounds, true);
        var box = e.CellBounds;
        var padding = DefaultCellStyle.Padding;
        paint(e.Graphics, new Rectangle(box.X + padding.Left, box.Y, box.Width - padding.Horizontal, box.Height - 1),
            Rows[e.RowIndex].Tag);
        e.Handled = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Rows.Count > 0 || emptyText.Length == 0)
            return;
        var top = ColumnHeadersVisible ? ColumnHeadersHeight : 0;
        TextRenderer.DrawText(e.Graphics, emptyText, Theme.Body,
            new Rectangle(Theme.Space, top + 4, Width - Theme.Space * 2, Height - top - 8), Theme.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | Painting.Wrapped);
    }

    protected override bool ProcessDataGridViewKey(KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter || IsCurrentCellInEditMode || RowActivated is null || SelectedRows.Count == 0)
            return base.ProcessDataGridViewKey(e);
        RowActivated.Invoke(this, EventArgs.Empty);
        return true;
    }
}
