using System.Drawing;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace OpenNest.WinForms.Tests.Screens;

/// <summary>
/// Reads a window as an operator sees it: texts cut off by the control that shows them, and texts
/// left in English when the app runs in Vietnamese.
/// </summary>
internal static partial class ScreenAudit
{
    private static readonly Lazy<HashSet<string>> English = new(EnglishWords);

    /// <summary>One line per problem: the control, what is wrong and its text.</summary>
    public static List<string> Problems(Control root)
    {
        var found = new List<string>();
        foreach (var control in Self(root))
        {
            found.AddRange(Texts(control).Where(IsEnglish).Select(text => $"english {Name(control)}: {Shown(text)}"));
            found.AddRange(Cut(control).Select(text => $"cut {Name(control)}: {Shown(text)}"));
        }
        return found.Distinct().ToList();
    }

    public static IEnumerable<Control> Self(Control root)
    {
        yield return root;
        foreach (Control child in root.Controls)
        {
            foreach (var control in Self(child))
                yield return control;
        }
    }

    /// <summary>The texts a control shows that the program chose, not the operator's own data.</summary>
    public static IEnumerable<string> Texts(Control control) => control switch
    {
        ToolStrip strip => Items(strip.Items).SelectMany(item => new[] { item.Text ?? "", item.ToolTipText ?? "" }),
        DataGridView grid => grid.Columns.Cast<DataGridViewColumn>()
            .SelectMany(column => new[] { column.HeaderText, column.ToolTipText }),
        ListView list => list.Columns.Cast<ColumnHeader>().Select(column => column.Text),
        ComboBox combo => combo.Items.Cast<object>().Select(item => combo.GetItemText(item) ?? ""),
        TextBox box => [box.PlaceholderText],
        TextBoxBase or UpDownBase or WebBrowserBase or MdiClient => [],
        ListBox or TreeView => [],
        _ => [control.Text],
    };

    public static bool IsEnglish(string text) =>
        LettersOnly().Matches(Hidden().Replace(text, " ")).Any(word => English.Value.Contains(word.Value.ToLowerInvariant()));

    private static IEnumerable<string> Cut(Control control)
    {
        // A page not shown yet is laid out when it is.
        if (!control.Visible || control.Width <= 1 || control.Height <= 1)
            return [];
        return control switch
        {
            Label { AutoSize: false, AutoEllipsis: false } label => TooBig(label, label.ClientSize - label.Padding.Size),
            CheckBox { AutoSize: false, Appearance: Appearance.Normal } or RadioButton { AutoSize: false } =>
                TooBig(control, control.ClientSize - new System.Drawing.Size(16, 0)),
            ButtonBase { AutoSize: false, AutoEllipsis: false } => TooBig(control, control.ClientSize - new System.Drawing.Size(4, 2)),
            Label or ButtonBase => Covered(control),
            GroupBox => TooBig(control, new System.Drawing.Size(control.Width - 12, 10000)),
            DataGridView { ColumnHeadersVisible: true } grid => CutHeaders(grid),
            ListView { View: View.Details } list => list.Columns.Cast<ColumnHeader>()
                .Where(column => column.Width > 0 && Measure(column.Text, list.Font, int.MaxValue).Width > column.Width)
                .Select(column => column.Text),
            ComboBox { DropDownStyle: ComboBoxStyle.DropDownList } combo when combo.SelectedItem != null =>
                Measure(combo.GetItemText(combo.SelectedItem)!, combo.Font, int.MaxValue).Width > combo.Width - 18
                    ? [combo.GetItemText(combo.SelectedItem)!] : [],
            ToolStrip strip => strip.Items.Cast<ToolStripItem>()
                .Where(item => item.Available && item.Placement != ToolStripItemPlacement.Main && !string.IsNullOrEmpty(item.Text))
                .Select(item => "(not on the bar) " + item.Text),
            TabControl { IsHandleCreated: true, Multiline: false, TabCount: > 1 } tabs
                when tabs.GetTabRect(tabs.TabCount - 1).Right > tabs.Width => ["(tabs) " + tabs.TabPages[^1].Text],
            _ => [],
        };
    }

    private static IEnumerable<string> TooBig(Control control, System.Drawing.Size room)
    {
        if (string.IsNullOrWhiteSpace(control.Text))
            return [];
        var needed = Measure(control.Text, control.Font, room.Width);
        // MeasureText adds a margin of a few pixels that drawing does not need.
        return needed.Width > room.Width + 6 || needed.Height > room.Height + 4 ? [control.Text] : [];
    }

    // A label that sizes itself can run under its neighbor or out of its panel.
    private static IEnumerable<string> Covered(Control control)
    {
        if (control.Parent is not { } parent || string.IsNullOrWhiteSpace(control.Text))
            return [];
        if (parent is not ScrollableControl { AutoScroll: true } && control.Bottom > parent.ClientSize.Height + 2)
            return [control.Text];
        if (parent is TableLayoutPanel or FlowLayoutPanel || control.Dock != DockStyle.None)
            return [];
        var outside = control.Right > parent.ClientSize.Width + 2 && parent is not ScrollableControl { AutoScroll: true };
        var covered = parent.Controls.Cast<Control>().Any(other => other != control && other.Visible && control.Visible
            && (other.Dock == DockStyle.None && other.Left > control.Left + 6 && other.Left < control.Right - 3
                    && System.Math.Min(other.Bottom, control.Bottom) - System.Math.Max(other.Top, control.Top) > 3
                || other.Dock is DockStyle.None or DockStyle.Bottom && other.Top > control.Top + 6
                    && other.Top < control.Bottom - 3 && other.Left < control.Right - 3 && other.Right > control.Left + 3));
        return outside || covered ? [control.Text] : [];
    }

    private static IEnumerable<string> CutHeaders(DataGridView grid)
    {
        foreach (DataGridViewColumn column in grid.Columns)
        {
            if (!column.Visible || column.HeaderText.Length == 0)
                continue;
            var font = column.HeaderCell.InheritedStyle?.Font ?? grid.Font;
            var needed = Measure(column.HeaderText, font, column.Width - 4);
            if (needed.Width > column.Width || needed.Height > grid.ColumnHeadersHeight + 2)
                yield return column.HeaderText;
        }
    }

    private static System.Drawing.Size Measure(string text, Font font, int width) =>
        TextRenderer.MeasureText(text, font, new System.Drawing.Size(width, int.MaxValue), TextFormatFlags.WordBreak);

    private static IEnumerable<ToolStripItem> Items(ToolStripItemCollection items)
    {
        foreach (ToolStripItem item in items)
        {
            yield return item;
            if (item is not ToolStripDropDownItem parent)
                continue;
            foreach (var child in Items(parent.DropDownItems))
                yield return child;
        }
    }

    private static string Name(Control control)
    {
        var names = new List<string>();
        for (var at = control; at != null && at is not Form; at = at.Parent)
            names.Insert(0, at.Name.Length > 0 ? at.Name : at.GetType().Name);
        return string.Join('/', names.TakeLast(3)) + $" [{control.Width}x{control.Height}]";
    }

    private static string Shown(string text) => text.ReplaceLineEndings("\\n");

    /// <summary>
    /// Words the English texts use and the Vietnamese ones do not, so DXF, laser or a unit counts
    /// as Vietnamese.
    /// </summary>
    private static HashSet<string> EnglishWords()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "vi");
        var english = new HashSet<string>();
        var allowed = new HashSet<string> { "opennest", "vietnamnest" };
        foreach (var file in Directory.GetFiles(folder, "*.json"))
        {
            using var catalog = JsonDocument.Parse(File.ReadAllText(file));
            if (catalog.RootElement.TryGetProperty("texts", out var texts))
                Read(texts);
            if (catalog.RootElement.TryGetProperty("in", out var files))
            {
                foreach (var own in files.EnumerateObject())
                    Read(own.Value);
            }
        }
        english.ExceptWith(allowed);
        return english;

        void Read(JsonElement texts)
        {
            foreach (var text in texts.EnumerateObject())
            {
                english.UnionWith(Words(text.Name));
                if (text.Value.ValueKind == JsonValueKind.String)
                    allowed.UnionWith(Words(text.Value.GetString()!));
            }
        }
    }

    private static IEnumerable<string> Words(string text) =>
        LettersOnly().Matches(Hidden().Replace(text, " ")).Select(word => word.Value.ToLowerInvariant());

    // Whole words of plain letters: "Thép" holds none, because é is a letter too.
    [GeneratedRegex(@"(?<![\p{L}\p{M}])[A-Za-z]{3,}(?![\p{L}\p{M}])")]
    private static partial Regex LettersOnly();

    [GeneratedRegex(@"\{\d[^}]*\}|https?://\S+|\S+\.\w{2,4}\b|&")]
    private static partial Regex Hidden();
}
