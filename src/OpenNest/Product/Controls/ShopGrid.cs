#nullable enable
using System.Drawing;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>A table with tall rows, no lines but thin ones between rows, and whole-row selection.</summary>
internal class ShopGrid : DataGridView
{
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
    }

    /// <summary>A column with its own width, or sharing what is left when <paramref name="fill"/> is above zero.</summary>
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
}
