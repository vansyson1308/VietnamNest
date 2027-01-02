using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DrawingSize = System.Drawing.Size;

namespace OpenNest.Translated
{
    /// <summary>
    /// Makes room for texts that are longer than the ones a window was laid out with. Room is an
    /// empty strip put in beside the text, right through its container: everything past the strip
    /// moves, everything across it stretches, and the container grows, up to the window itself.
    /// Rows and columns that lined up still do.
    /// </summary>
    internal static class TextRoom
    {
        // Each step makes room for one text. A window that still wants more is at the screen's size.
        private const int MaximumSteps = 150;
        private const int Gap = 4;
        private const int ButtonPadding = 14;
        private const int ListArrowWidth = 24;

        /// <summary>Two controls this close to one line are meant to be on it.</summary>
        private const int LineTolerance = 6;

        private enum Axis
        {
            X,
            Y,
        }

        internal static void Make(Control root)
        {
            var refused = new HashSet<(Control, Axis)>();
            for (var step = 0; step < MaximumSteps && MakeOne(root, refused); step++)
            {
            }
        }

        private static bool MakeOne(Control container, HashSet<(Control, Axis)> refused)
        {
            foreach (Control child in container.Controls)
            {
                if (MakeOne(child, refused))
                    return true;
            }
            if (container is DataGridView grid)
                FitHeaders(grid);
            else if (container is ListView list)
                FitHeaders(list);
            foreach (Control child in container.Controls)
            {
                foreach (var axis in new[] { Axis.X, Axis.Y })
                {
                    if (refused.Contains((child, axis)) || Lacking(container, child, axis) is not { } lack)
                        continue;
                    if (!lack.Make() || Lacking(container, child, axis) is { } left && left.Amount >= lack.Amount)
                        refused.Add((child, axis));
                    return true;
                }
            }
            return false;
        }

        /// <summary>Room a text lacks, and how to make it.</summary>
        private sealed record Lack(int Amount, Func<bool> Make);

        private static Lack Lacking(Control container, Control child, Axis axis)
        {
            var missing = Missing(child, axis);
            if (missing > 0)
                return new(missing, () => Grow(child, axis, missing));
            if (!child.AutoSize || !HoldsText(child) || container is ScrollableControl { AutoScroll: true })
                return null;
            var end = End(child.Bounds, axis);
            if (container is TableLayoutPanel)
            {
                // A row is as high as its texts would be unwrapped, so wrapped ones can run out of the table.
                var below = end - container.ClientSize.Height;
                return axis == Axis.Y && below > 0 && child is Label ? new(below, () => Grow(container, axis, below)) : null;
            }
            if (child.Dock != DockStyle.None || container is FlowLayoutPanel)
                return null;
            var edge = Edge(container, axis);
            if (end > edge && Start(child.Bounds, axis) >= 0 && Start(child.Bounds, axis) < edge)
                return new(end - edge, () => Open(container, axis, edge, end - edge + Gap));
            return Overlapped(container, child, axis) is { } next
                ? new(end - Start(next.Bounds, axis), () =>
                    Open(container, axis, Start(next.Bounds, axis), end - Start(next.Bounds, axis) + Gap))
                : null;
        }

        /// <summary>Where the room for controls placed by hand ends: at the first one docked there.</summary>
        private static int Edge(Control container, Axis axis)
        {
            var far = axis == Axis.X ? DockStyle.Right : DockStyle.Bottom;
            return container.Controls.Cast<Control>()
                .Where(child => child.Dock == far && child.Visible)
                .Select(child => Start(child.Bounds, axis))
                .Append(Length(container.ClientSize, axis))
                .Min();
        }

        private static bool HoldsText(Control control) =>
            control is Label or ButtonBase || control.Controls.Count > 0 && control is not Form;

        // The nearest control to the right, or below, that this one now covers.
        private static Control Overlapped(Control container, Control child, Axis axis)
        {
            var across = axis == Axis.X ? Axis.Y : Axis.X;
            var slack = axis == Axis.X ? 0 : 2;
            return container.Controls.Cast<Control>()
                .Where(other => other != child && other.Dock == DockStyle.None
                    && Start(other.Bounds, axis) > Start(child.Bounds, axis) + LineTolerance
                    && Start(other.Bounds, axis) < End(child.Bounds, axis) - slack
                    && System.Math.Min(End(other.Bounds, across), End(child.Bounds, across))
                        - System.Math.Max(Start(other.Bounds, across), Start(child.Bounds, across)) > 3)
                .MinBy(other => Start(other.Bounds, axis));
        }

        /// <summary>How much longer a control must be for its text; zero when it fits.</summary>
        private static int Missing(Control control, Axis axis)
        {
            if (control.Width <= 1 || control.Height <= 1)
                return 0;
            return control switch
            {
                TabControl tabs when axis == Axis.X => MissingForTabs(tabs),
                ComboBox combo when axis == Axis.X => MissingForList(combo),
                GroupBox box when axis == Axis.X && !box.AutoSize =>
                    TextSize(box).Width + 2 * ButtonPadding - box.Width,
                FlowLayoutPanel { AutoScroll: false } flow
                    when !flow.AutoSize || flow.Dock is DockStyle.Top or DockStyle.Bottom && !flow.WrapContents =>
                    MissingForFlow(flow, axis),
                Label { AutoSize: false, AutoEllipsis: false } label => MissingForLabel(label, axis),
                ButtonBase { AutoSize: false, AutoEllipsis: false } button when axis == Axis.X =>
                    MissingForButton(button),
                _ => 0,
            };
        }

        private static int MissingForLabel(Label label, Axis axis)
        {
            if (label.Text.Length == 0)
                return 0;
            var needed = TextSize(label);
            var inside = label.ClientSize - label.Padding.Size;
            var oneLine = inside.Height < 2 * label.Font.Height - 2 && !label.Text.Contains('\n');
            if (oneLine)
                return axis == Axis.X ? needed.Width - inside.Width : 0;
            if (axis == Axis.X)
                return 0;
            var wrapped = TextRenderer.MeasureText(label.Text, label.Font, new DrawingSize(inside.Width, int.MaxValue),
                TextFormatFlags.WordBreak);
            // Drawn lines stand a little further apart than measured ones.
            var lines = wrapped.Height / label.Font.Height;
            return wrapped.Height + (lines > 1 ? 2 * lines : 0) - inside.Height;
        }

        private static int MissingForButton(ButtonBase button)
        {
            if (button.Text.Length == 0)
                return 0;
            var beside = button.Image != null && button.TextImageRelation is TextImageRelation.ImageBeforeText
                or TextImageRelation.TextBeforeImage ? button.Image.Width : 0;
            var mark = button is CheckBox { Appearance: Appearance.Normal } or RadioButton { Appearance: Appearance.Normal }
                ? 18 : ButtonPadding;
            var wraps = button.Height >= 2 * button.Font.Height + 8;
            var needed = wraps
                ? TextRenderer.MeasureText(button.Text, button.Font,
                    new DrawingSize(button.Width - mark - beside, int.MaxValue), TextFormatFlags.WordBreak)
                : TextSize(button);
            return wraps && needed.Height <= button.Height - 6 && needed.Width <= button.Width - mark - beside
                ? 0
                : needed.Width + mark + beside - button.Width;
        }

        private static int MissingForList(ComboBox combo)
        {
            if (combo.DropDownStyle != ComboBoxStyle.DropDownList || combo.Items.Count == 0)
                return 0;
            var widest = combo.Items.Cast<object>()
                .Max(item => TextRenderer.MeasureText(combo.GetItemText(item), combo.Font).Width);
            combo.DropDownWidth = System.Math.Max(combo.DropDownWidth, System.Math.Min(widest + ListArrowWidth, 600));
            // A list of typed names can hold one very long one: the open list shows it in full.
            return combo.Dock == DockStyle.None ? System.Math.Min(widest + ListArrowWidth, 260) - combo.Width : 0;
        }

        private static int MissingForTabs(TabControl tabs)
        {
            if (tabs.TabCount == 0 || tabs.Multiline || !tabs.IsHandleCreated || tabs.Alignment != TabAlignment.Top)
                return 0;
            var last = tabs.GetTabRect(tabs.TabCount - 1);
            var first = tabs.GetTabRect(0);
            return last.Right - first.Left + 2 * Gap - tabs.Width;
        }

        private static int MissingForFlow(FlowLayoutPanel flow, Axis axis)
        {
            var shown = flow.Controls.Cast<Control>().ToList();
            if (shown.Count == 0)
                return 0;
            var across = flow.FlowDirection is FlowDirection.LeftToRight or FlowDirection.RightToLeft;
            var one = shown.Max(child => child.Height + child.Margin.Vertical);
            var single = across && (!flow.WrapContents || flow.Height < 2 * one);
            if (!single)
                return 0;
            return axis == Axis.X
                ? shown.Sum(child => child.Width + child.Margin.Horizontal) + flow.Padding.Horizontal - flow.Width
                : 0;
        }

        /// <summary>Makes one control longer, and everything that holds it as much as that takes.</summary>
        private static bool Grow(Control control, Axis axis, int amount)
        {
            switch (control.Parent)
            {
                case null:
                    return GrowWindow(control as Form, axis, amount);
                case TableLayoutPanel table:
                    return GrowCell(table, control, axis, amount);
                case FlowLayoutPanel:
                    SetLength(control, axis, amount);
                    return true;
                case SplitterPanel panel:
                    return GrowPane(panel, axis, amount);
            }
            if (control is Form form)
                return GrowWindow(form, axis, amount);
            var along = axis == Axis.X
                ? control.Dock is DockStyle.Left or DockStyle.Right
                : control.Dock is DockStyle.Top or DockStyle.Bottom;
            if (along)
            {
                SetLength(control, axis, amount);
                return true;
            }
            if (control.Dock != DockStyle.None || control is TabPage)
                return Grow(control.Parent, axis, amount);
            return Open(control.Parent, axis, End(control.Bounds, axis), amount, control);
        }

        private static bool GrowWindow(Form form, Axis axis, int amount)
        {
            if (form == null || form.IsMdiChild || form.WindowState != FormWindowState.Normal)
                return false;
            var screen = Screen.FromControl(form).WorkingArea.Size;
            if (Length(form.Size, axis) + amount > Length(screen, axis))
                return false;
            SetLength(form, axis, amount);
            if (form.StartPosition is FormStartPosition.CenterParent or FormStartPosition.CenterScreen)
                form.Location -= axis == Axis.X ? new DrawingSize(amount / 2, 0) : new DrawingSize(0, amount / 2);
            return true;
        }

        private static bool GrowPane(SplitterPanel panel, Axis axis, int amount)
        {
            if (panel.Parent is not SplitContainer split)
                return false;
            var sideBySide = split.Orientation == Orientation.Vertical;
            if (sideBySide != (axis == Axis.X))
                return Grow(split, axis, amount);
            // The pane that keeps its size when the window is stretched is the one that holds settings.
            if (panel == split.Panel1)
            {
                if (split.SplitterDistance + amount > Length(split.Size, axis) - split.Panel2MinSize - split.SplitterWidth)
                    return false;
                split.SplitterDistance += amount;
                return true;
            }
            if (split.SplitterDistance - amount < split.Panel1MinSize)
                return false;
            split.SplitterDistance -= amount;
            return true;
        }

        private static bool GrowCell(TableLayoutPanel table, Control control, Axis axis, int amount)
        {
            var at = table.GetPositionFromControl(control);
            var index = axis == Axis.X ? at.Column : at.Row;
            TableLayoutStyleCollection styles = axis == Axis.X ? table.ColumnStyles : table.RowStyles;
            var style = index >= 0 && index < styles.Count ? styles[index] : null;
            var room = Length(new DrawingSize(table.GetColumnWidths().ElementAtOrDefault(at.Column),
                table.GetRowHeights().ElementAtOrDefault(at.Row)), axis);
            if (style?.SizeType == SizeType.Absolute)
            {
                if (style is ColumnStyle column)
                    column.Width += amount;
                else if (style is RowStyle row)
                    row.Height += amount;
            }
            else if (axis == Axis.Y && style is RowStyle { SizeType: SizeType.AutoSize } fitted && control.Dock == DockStyle.Fill)
            {
                fitted.SizeType = SizeType.Absolute;
                fitted.Height = room + amount;
                if (Spare(table) >= amount)
                    return true;
            }
            else if (control.Dock == DockStyle.None && control.Anchor is not (AnchorStyles.Left | AnchorStyles.Right)
                && Length(control.Size, axis) + amount <= room)
            {
                SetLength(control, axis, amount);
                return true;
            }
            else if (control.Dock == DockStyle.None)
                SetLength(control, axis, amount);
            return table.AutoSize || Grow(table, axis, amount);
        }

        /// <summary>The height that rows with no content of their own are left with.</summary>
        private static int Spare(TableLayoutPanel table) =>
            table.GetRowHeights()
                .Where((_, row) => row < table.RowStyles.Count && table.RowStyles[row].SizeType == SizeType.Percent
                    && !table.Controls.Cast<Control>().Any(child => table.GetRow(child) == row))
                .Sum();

        /// <summary>
        /// Puts an empty strip into <paramref name="container"/> at <paramref name="at"/>.
        /// <paramref name="stretched"/> ends there and is the one that wants it.
        /// </summary>
        private static bool Open(Control container, Axis axis, int at, int amount, Control stretched = null)
        {
            if (container is TableLayoutPanel or FlowLayoutPanel)
                return false;
            var wanted = new List<(Control Control, Rectangle Bounds)>();
            foreach (Control child in container.Controls)
            {
                if (child.Dock != DockStyle.None)
                    continue;
                var bounds = child.Bounds;
                if (child == stretched)
                    bounds = Longer(bounds, axis, amount);
                else if (Start(bounds, axis) >= at - (stretched == null ? LineTolerance : 0))
                    bounds.Offset(axis == Axis.X ? amount : 0, axis == Axis.Y ? amount : 0);
                else if (End(bounds, axis) > at && Stretches(child, axis))
                    bounds = Longer(bounds, axis, amount);
                wanted.Add((child, bounds));
            }
            var lowest = wanted.Count == 0 ? 0 : wanted.Max(item => End(item.Bounds, axis));
            var fits = lowest + Gap <= Edge(container, axis) && !Anchored(wanted, axis);
            if (!fits && !container.AutoSize && !(container is ScrollableControl { AutoScroll: true })
                && !Grow(container, axis, amount))
                return false;
            foreach (var (child, bounds) in wanted)
            {
                if (child.Bounds != bounds)
                    child.Bounds = bounds;
            }
            return true;
        }

        // Something kept at the far edge must stay there, so the container itself has to grow.
        private static bool Anchored(List<(Control Control, Rectangle Bounds)> wanted, Axis axis)
        {
            var far = axis == Axis.X ? AnchorStyles.Right : AnchorStyles.Bottom;
            return wanted.Any(item => item.Control.Anchor.HasFlag(far) && item.Control.Bounds != item.Bounds);
        }

        private static bool Stretches(Control control, Axis axis) =>
            axis == Axis.Y
                ? control.Controls.Count > 0 && control is not UpDownBase
                : control is TextBoxBase or ListControl or ListView or DataGridView or GroupBox or TabControl
                    || control.Controls.Count > 0 && control is not UpDownBase
                    || control is Label { AutoSize: false };

        private static void FitHeaders(DataGridView grid)
        {
            if (!grid.ColumnHeadersVisible)
                return;
            foreach (DataGridViewColumn column in grid.Columns)
            {
                var font = column.HeaderCell.InheritedStyle?.Font ?? grid.Font;
                // Headers wrap between words, so a column must hold its longest word.
                var word = column.HeaderText.Split(' ').Max(part => TextRenderer.MeasureText(part, font).Width);
                var needed = word + (column.SortMode == DataGridViewColumnSortMode.Automatic ? 22 : 10);
                if (column.Width < needed)
                    column.Width = needed;
            }
            if (grid.ColumnHeadersHeightSizeMode != DataGridViewColumnHeadersHeightSizeMode.AutoSize)
                grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        }

        private static void FitHeaders(ListView list)
        {
            if (list.View != View.Details || list.HeaderStyle == ColumnHeaderStyle.None)
                return;
            foreach (ColumnHeader column in list.Columns)
            {
                var needed = TextRenderer.MeasureText(column.Text, list.Font).Width + 12;
                if (column.Width > 0 && column.Width < needed)
                    column.Width = needed;
            }
        }

        private static DrawingSize TextSize(Control control) => TextRenderer.MeasureText(control.Text, control.Font);

        private static int Start(Rectangle bounds, Axis axis) => axis == Axis.X ? bounds.Left : bounds.Top;

        private static int End(Rectangle bounds, Axis axis) => axis == Axis.X ? bounds.Right : bounds.Bottom;

        private static int Length(DrawingSize size, Axis axis) => axis == Axis.X ? size.Width : size.Height;

        private static Rectangle Longer(Rectangle bounds, Axis axis, int amount) => axis == Axis.X
            ? bounds with { Width = bounds.Width + amount }
            : bounds with { Height = bounds.Height + amount };

        private static void SetLength(Control control, Axis axis, int amount)
        {
            if (axis == Axis.X)
                control.Width += amount;
            else
                control.Height += amount;
        }
    }
}
