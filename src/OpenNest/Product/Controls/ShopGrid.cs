#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>A table with tall rows, no lines but thin ones between rows, and whole-row selection.</summary>
internal class ShopGrid : DataGridView
{
    private readonly Dictionary<string, Action<Graphics, Rectangle, object?>> painters = [];
    private string emptyText = "";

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
        Columns.Add(column);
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
