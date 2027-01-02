#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>Picks one item from a list. A long list opens with a search field on top.</summary>
internal sealed class ChoiceBox : Control
{
    private const int SidePadding = 10;
    private const int SearchFrom = 12;
    private const int ShownRows = 10;
    private const int RowHeight = 30;

    private IReadOnlyList<(string Text, object? Value)> items = [];
    private int selectedIndex = -1;
    private DateTime closedAt;
    private string hint = "Chọn";

    public ChoiceBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Font = Theme.Body;
        Size = new Size(200, Theme.FieldHeight);
        Margin = new Padding(0);
        AccessibleRole = AccessibleRole.ComboBox;
    }

    /// <summary>Raised when the person picks another item; never for a choice made in code.</summary>
    public event EventHandler? Picked;

    /// <summary>Shown while nothing is chosen.</summary>
    public string Hint
    {
        get => hint;
        set
        {
            hint = value;
            Invalidate();
        }
    }

    public int Count => items.Count;

    public int SelectedIndex
    {
        get => selectedIndex;
        set
        {
            selectedIndex = value >= 0 && value < items.Count ? value : -1;
            AccessibleDescription = SelectedText;
            Invalidate();
        }
    }

    public string SelectedText => selectedIndex < 0 ? "" : items[selectedIndex].Text;
    public object? SelectedValue => selectedIndex < 0 ? null : items[selectedIndex].Value;

    /// <summary>Replaces the list and keeps the chosen value when the new list has it too.</summary>
    public void SetItems<T>(IEnumerable<T> values, Func<T, string> textOf)
    {
        var chosen = SelectedValue;
        items = values.Select(value => (textOf(value), (object?)value)).ToList();
        Select(chosen);
    }

    public void Select(object? value)
    {
        var at = -1;
        for (var i = 0; i < items.Count && at < 0; i++)
        {
            if (Equals(items[i].Value, value))
                at = i;
        }
        SelectedIndex = at;
    }

    protected override AccessibleObject CreateAccessibilityInstance() => new ChoiceAccessibility(this);

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var opens = e.KeyCode is Keys.Space or Keys.Enter or Keys.F4 || (e.Alt && e.KeyCode == Keys.Down);
        if (opens)
            Open();
        else if (e.KeyCode is Keys.Down or Keys.Up && items.Count > 0)
            Pick(System.Math.Clamp(selectedIndex + (e.KeyCode == Keys.Down ? 1 : -1), 0, items.Count - 1));
        else
            return;
        e.Handled = true;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        // The click that closed the open list also lands here; it must not open it again.
        if (e.Button == MouseButtons.Left && (DateTime.UtcNow - closedAt).TotalMilliseconds > 200)
            Open();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Painting.Behind(this));
        Painting.Box(graphics, ClientRectangle, Enabled ? Theme.Surface : Theme.Page,
            Focused ? Theme.Accent : Theme.FieldBorder);
        var text = selectedIndex < 0 ? hint : SelectedText;
        var color = !Enabled ? Theme.Disabled : selectedIndex < 0 ? Theme.Muted : Theme.Text;
        var box = new Rectangle(SidePadding - 3, 0, Width - SidePadding - 24, Height);
        TextRenderer.DrawText(graphics, text, Font, box, color, Painting.OneLine);
        Icons.Draw(graphics, IconKind.Down, new RectangleF(Width - 26, (Height - 16) / 2f, 16, 16),
            Enabled ? Theme.Muted : Theme.Disabled);
    }

    private void Pick(int index)
    {
        if (index < 0 || index >= items.Count || index == selectedIndex)
            return;
        SelectedIndex = index;
        Picked?.Invoke(this, EventArgs.Empty);
    }

    private void Open()
    {
        if (items.Count == 0 || !Enabled)
            return;
        var list = new ChoiceList(items.Select(item => item.Text).ToList(), selectedIndex, items.Count >= SearchFrom)
        {
            Size = ListSize(),
        };
        var popup = new ToolStripDropDown
        {
            Padding = new Padding(1),
            BackColor = Theme.FieldBorder,
            DropShadowEnabled = true
        };
        popup.Items.Add(new ToolStripControlHost(list)
        {
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            AutoSize = false,
            Size = list.Size
        });
        list.Chosen += index =>
        {
            popup.Close();
            Focus();
            Pick(index);
        };
        popup.Closed += (_, _) =>
        {
            closedAt = DateTime.UtcNow;
            BeginInvoke(popup.Dispose);
        };
        popup.Show(this, new Point(0, Height + 2));
        list.Start();
    }

    private Size ListSize()
    {
        var widest = items.Max(item => Painting.Measure(item.Text, Font).Width) + 44;
        var search = items.Count >= SearchFrom ? ChoiceList.SearchHeight : 0;
        return new Size(System.Math.Clamp(widest, Width - 2, System.Math.Max(Width, 460)),
            System.Math.Min(items.Count, ShownRows) * RowHeight + search + 2);
    }

    /// <summary>Tells screen readers the chosen item as the field's value.</summary>
    private sealed class ChoiceAccessibility(ChoiceBox owner) : ControlAccessibleObject(owner)
    {
        public override string? Value
        {
            get => owner.SelectedText;
            set { }
        }
    }

    private sealed class ChoiceList : Panel
    {
        public const int SearchHeight = 44;

        private readonly IReadOnlyList<string> texts;
        private readonly ListBox list;
        private readonly TextField? search;
        private List<int> shown;

        public ChoiceList(IReadOnlyList<string> texts, int selected, bool hasSearch)
        {
            this.texts = texts;
            shown = Enumerable.Range(0, texts.Count).ToList();
            BackColor = Theme.Surface;
            list = new ListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = RowHeight,
                IntegralHeight = false,
                Font = Theme.Body,
            };
            list.Items.AddRange([.. texts]);
            list.SelectedIndex = selected;
            list.DrawItem += DrawRow;
            list.MouseMove += (_, e) => Highlight(list.IndexFromPoint(e.Location));
            list.MouseClick += (_, e) => Choose(list.IndexFromPoint(e.Location));
            list.KeyDown += HandleKey;
            Controls.Add(list);
            if (!hasSearch)
                return;
            search = new TextField("Gõ để tìm") { Dock = DockStyle.Fill };
            search.ValueChanged += (_, _) => Filter();
            search.Input.KeyDown += HandleKey;
            var top = new Panel { Dock = DockStyle.Top, Height = SearchHeight, Padding = new Padding(4) };
            top.Controls.Add(search);
            Controls.Add(top);
        }

        public event Action<int>? Chosen;

        public void Start()
        {
            if (search is not null)
                search.Input.Focus();
            else
                list.Focus();
        }

        private void Filter()
        {
            var words = PlainText.Of(search!.Value).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            shown = Enumerable.Range(0, texts.Count)
                .Where(i => words.All(word => PlainText.Of(texts[i]).Contains(word, StringComparison.Ordinal)))
                    .ToList();
            list.BeginUpdate();
            list.Items.Clear();
            list.Items.AddRange([.. shown.Select(i => texts[i])]);
            if (shown.Count > 0)
                list.SelectedIndex = 0;
            list.EndUpdate();
        }

        private void HandleKey(object? sender, KeyEventArgs e)
        {
            var step = e.KeyCode switch { Keys.Down => 1, Keys.Up => -1, _ => 0 };
            if (e.KeyCode == Keys.Enter)
                Choose(list.SelectedIndex);
            else if (step != 0 && sender != list && list.Items.Count > 0)
                list.SelectedIndex = System.Math.Clamp(list.SelectedIndex + step, 0, list.Items.Count - 1);
            else
                return;
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        private void Highlight(int row)
        {
            if (row >= 0 && row < list.Items.Count && row != list.SelectedIndex)
                list.SelectedIndex = row;
        }

        private void Choose(int row)
        {
            if (row >= 0 && row < shown.Count)
                Chosen?.Invoke(shown[row]);
        }

        private void DrawRow(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0)
                return;
            var isSelected = (e.State & DrawItemState.Selected) != 0;
            using var back = new SolidBrush(isSelected ? Theme.AccentSoft : Theme.Surface);
            e.Graphics.FillRectangle(back, e.Bounds);
            var box = Rectangle.Inflate(e.Bounds, -6, 0);
            TextRenderer.DrawText(e.Graphics, (string)list.Items[e.Index], Theme.Body, box, Theme.Text,
                Painting.OneLine);
        }
    }
}
