using System.Text;
using OpenNest.Product;
using OpenNest.Product.Controls;

namespace VietnamNest.Shop.UiTests;

/// <summary>Finds what a person would see as sloppy: cut-off texts, controls over each other or outside.</summary>
internal static class LayoutCheck
{
    /// <summary>Fails with every problem found, each with the path to its control.</summary>
    public static void AssertClean(Control root)
    {
        var problems = Problems(root);
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    public static IReadOnlyList<string> Problems(Control root)
    {
        var problems = new List<string>();
        Visit(root, problems);
        CheckTabOrder(root, problems);
        return problems;
    }

    private static void Visit(Control parent, List<string> problems)
    {
        if (!parent.Visible || parent is Toast)
            return;
        if (parent is DataGridView grid)
        {
            CheckColumns(grid, problems);
            return;
        }
        CheckText(parent, problems);
        var children = parent.Controls.Cast<Control>().Where(IsShown).ToList();
        foreach (var child in children)
        {
            CheckInside(parent, child, problems);
            Visit(child, problems);
        }
        for (var i = 0; i < children.Count; i++)
        {
            foreach (var other in children.Skip(i + 1).Where(other => Overlap(children[i], other)))
                problems.Add($"{PathOf(children[i])} {children[i].Bounds} covers {PathOf(other)} {other.Bounds}");
        }
    }

    // A header cell keeps two pixels free on either side of its text, besides the padding of its style.
    private const int HeaderMargins = 4;

    /// <summary>Every column is in view without scrolling sideways, and its title is not cut off.</summary>
    private static void CheckColumns(DataGridView grid, List<string> problems)
    {
        var width = grid.Columns.GetColumnsWidth(DataGridViewElementStates.Visible);
        if (width > grid.DisplayRectangle.Width + 1)
            problems.Add($"{PathOf(grid)} has {width} px of columns in {grid.DisplayRectangle.Width}");
        if (!grid.ColumnHeadersVisible)
            return;
        foreach (DataGridViewColumn column in grid.Columns)
        {
            var style = grid.ColumnHeadersDefaultCellStyle;
            var needed = TextRenderer.MeasureText(column.HeaderText, style.Font).Width + style.Padding.Horizontal
                + HeaderMargins;
            if (column.HeaderText.Length > 0 && column.Visible && needed > column.Width)
                problems.Add($"{PathOf(grid)} column \"{column.HeaderText}\" is {column.Width} and needs {needed}");
        }
    }

    private static bool IsShown(Control control) =>
        control.Visible && control.Width > 0 && control.Height > 0 && control is not Toast;

    private static bool Overlap(Control a, Control b)
    {
        var shared = Rectangle.Intersect(a.Bounds, b.Bounds);
        return shared.Width > 1 && shared.Height > 1;
    }

    private static void CheckInside(Control parent, Control child, List<string> problems)
    {
        // A page that scrolls may be higher than its frame, never wider.
        var scrolls = parent is ScrollableControl { AutoScroll: true };
        var tooLow = !scrolls && child.Bottom > parent.ClientSize.Height + 1;
        if (child.Left < -1 || (child.Top < -1 && !scrolls) || child.Right > parent.ClientSize.Width + 1 || tooLow)
            problems.Add($"{PathOf(child)} {child.Bounds} sticks out of {parent.ClientSize}");
    }

    private static void CheckText(Control control, List<string> problems)
    {
        switch (control)
        {
            case ShopButton button:
                if (button.Text.Length == 0
                    && (string.IsNullOrEmpty(button.AccessibleName) || Ui.TipOf(button).Length == 0))
                    problems.Add($"{PathOf(button)} has no text and no tooltip");
                CheckSize(button, button.GetPreferredSize(Size.Empty), problems);
                break;
            case SegmentBar bar:
                CheckSize(bar, new Size(bar.SmallestWidth, bar.Height), problems);
                break;
            case TextBox box:
                if (string.IsNullOrEmpty(box.AccessibleName))
                    problems.Add($"{PathOf(box)} has no name for screen readers");
                break;
            case TabStrip tabs:
                CheckSize(tabs, new Size(tabs.SmallestWidth, tabs.Height), problems);
                break;
            case NavButton button:
                CheckSize(button, button.GetPreferredSize(Size.Empty), problems);
                break;
            case Label { AutoEllipsis: false } label when label.Text.Length > 0:
                CheckSize(label, TextRenderer.MeasureText(label.Text, label.Font,
                    new Size(label.Width - label.Padding.Horizontal, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix) + label.Padding.Size, problems);
                break;
        }
        if (control.Font.SizeInPoints < 10 && control is Label or ButtonBase)
            problems.Add($"{PathOf(control)} has {control.Font.SizeInPoints} pt text");
    }

    private static void CheckSize(Control control, Size needed, List<string> problems)
    {
        if (needed.Width > control.Width + 2 || needed.Height > control.Height + 2)
            problems.Add($"{PathOf(control)} is {control.Size} and its text needs {needed}");
    }

    /// <summary>Within one container Tab goes right and down, never back up to the left.</summary>
    private static void CheckTabOrder(Control root, List<string> problems)
    {
        foreach (var parent in Descendants(root).Where(control => control is not DataGridView))
        {
            var stops = parent.Controls.Cast<Control>().Where(IsShown).Where(HasStop)
                .OrderBy(control => control.TabIndex).ToList();
            foreach (var (first, next) in stops.Zip(stops.Skip(1)))
            {
                if (next.Bottom <= first.Top && next.Left <= first.Left && parent is not ShopPage)
                    problems.Add($"Tab goes from {PathOf(first)} back up to {PathOf(next)}");
            }
        }
    }

    private static bool HasStop(Control control) =>
        (control.TabStop && control.CanSelect) || control.Controls.Cast<Control>().Any(HasStop);

    private static IEnumerable<Control> Descendants(Control root) =>
        root.Controls.Cast<Control>().Where(IsShown).SelectMany(Descendants).Prepend(root);

    private static string PathOf(Control control)
    {
        var path = new StringBuilder();
        for (var at = control; at is not null and not Form; at = at.Parent)
        {
            var text = at.Text.Length is > 0 and < 40 ? $"\"{at.Text}\"" : "";
            path.Insert(0, $"/{at.GetType().Name}{text}");
        }
        return path.ToString();
    }
}
