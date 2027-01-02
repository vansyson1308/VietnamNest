#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Model;
using OpenNest.Product.Pages.Signs.Pictures;
using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Signs.Widgets;

/// <summary>The fonts to choose from and how they look, shared by every line of text.</summary>
internal sealed class FontShelf(InstalledFonts fonts)
{
    private IReadOnlyList<InstalledFont> listed = [];

    public FontSamples Samples { get; } = new(fonts);

    /// <summary>Kept when the person ticks it, for the next time.</summary>
    public bool OnlyVietnamese { get; set; } = true;

    public IReadOnlyList<InstalledFont> Listed => listed;

    /// <summary>Looks at the font folders again. The first time takes a second or two.</summary>
    public async Task<IReadOnlyList<InstalledFont>> RefreshAsync() => listed = await Task.Run(fonts.List);
}

/// <summary>Shows the font of a line and opens a list where every font is drawn with the line's own text.</summary>
internal sealed class FontField : Control
{
    private readonly FontShelf shelf;
    private FontChoice? choice;
    private string sample = "";
    private DateTime closedAt;

    public FontField(FontShelf shelf)
    {
        this.shelf = shelf;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        Margin = new Padding(0);
        Size = new Size(200, Theme.FieldHeight);
        AccessibleRole = AccessibleRole.ComboBox;
    }

    public event Action<FontChoice>? Picked;

    /// <param name="text">What the list draws each font with; empty for a usual word.</param>
    public void Show(FontChoice? font, string text)
    {
        (choice, sample) = (font, text);
        AccessibleName = font is null ? "Chọn font" : $"Font {FontCatalog.NameOf(font)}";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Painting.Behind(this));
        Painting.Box(graphics, ClientRectangle, Theme.Surface, Focused ? Theme.Accent : Theme.FieldBorder);
        var text = choice is null ? "Chọn font" : FontCatalog.NameOf(choice);
        TextRenderer.DrawText(graphics, text, Theme.Body, new Rectangle(7, 0, Width - 36, Height), Theme.Text,
            Painting.OneLine);
        Icons.Draw(graphics, IconKind.Down, new RectangleF(Width - 26, (Height - 16) / 2f, 16, 16), Theme.Muted);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        // The click that closed the open list also lands here; it must not open it again.
        if (e.Button == MouseButtons.Left && (DateTime.UtcNow - closedAt).TotalMilliseconds > 200)
            Open();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is not (Keys.Space or Keys.Enter or Keys.F4 or Keys.Down))
            return;
        e.Handled = true;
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

    private void Open()
    {
        var list = new FontList(shelf, choice, sample) { Size = new Size(System.Math.Max(Width, 420), 440) };
        var popup = new ToolStripDropDown { Padding = new Padding(1), BackColor = Theme.FieldBorder };
        popup.Items.Add(new ToolStripControlHost(list)
        {
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            AutoSize = false,
            Size = list.Size,
        });
        list.Chosen += font =>
        {
            popup.Close();
            Focus();
            Show(font, sample);
            Picked?.Invoke(font);
        };
        popup.Closed += (_, _) =>
        {
            closedAt = DateTime.UtcNow;
            if (IsHandleCreated)
                BeginInvoke(popup.Dispose);
        };
        popup.Show(this, new Point(0, Height + 2));
        list.Start();
    }
}

/// <summary>Every font with a sample, a search field, and a tick that hides fonts without Vietnamese marks.</summary>
internal sealed class FontList : Panel
{
    private const int RowHeight = 62;
    private const int LongestSample = 28;
    private const string UsualSample = "Cà Phê Đường 123";

    private readonly FontShelf shelf;
    private readonly string sample;
    private readonly TextField search = new("Tìm font");
    private readonly ListBox list;
    private readonly CheckBox onlyVietnamese;
    private FontChoice? current;
    private IReadOnlyList<InstalledFont> shown = [];

    public FontList(FontShelf shelf, FontChoice? current, string text)
    {
        (this.shelf, this.current) = (shelf, current);
        sample = text.Trim() is { Length: > 0 } typed
            ? typed[..System.Math.Min(typed.Length, LongestSample)]
            : UsualSample;
        BackColor = Theme.Surface;
        list = new SmoothList
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = RowHeight,
            IntegralHeight = false,
            AccessibleName = "Các font",
        };
        onlyVietnamese = new CheckBox
        {
            Text = "Chỉ hiện font đủ dấu tiếng Việt",
            Font = Theme.Small,
            Checked = shelf.OnlyVietnamese,
            Dock = DockStyle.Bottom,
            Height = 34,
            Padding = new Padding(10, 0, 0, 0),
            BackColor = Theme.Page,
        };
        search.Dock = DockStyle.Fill;
        var top = new Panel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(5) };
        top.Controls.Add(search);
        Controls.Add(list);
        Controls.Add(onlyVietnamese);
        Controls.Add(top);
        search.ValueChanged += (_, _) => Fill();
        search.Input.KeyDown += HandleKey;
        list.KeyDown += HandleKey;
        list.DrawItem += DrawRow;
        list.MouseClick += (_, e) => Choose(list.IndexFromPoint(e.Location));
        onlyVietnamese.CheckedChanged += (_, _) =>
        {
            shelf.OnlyVietnamese = onlyVietnamese.Checked;
            Fill();
        };
        Fill();
    }

    public event Action<FontChoice>? Chosen;

    public async void Start()
    {
        search.Input.Focus();
        var before = shelf.Listed;
        var now = await shelf.RefreshAsync();
        if (!IsDisposed && !before.SequenceEqual(now))
            Fill();
    }

    private void Fill()
    {
        shown = FontCatalog.Find(shelf.Listed, search.Value, onlyVietnamese.Checked);
        list.BeginUpdate();
        list.Items.Clear();
        list.Items.AddRange([.. shown.Select(FontCatalog.NameOf)]);
        var at = shown.ToList().FindIndex(font => font.FilePath == current?.FilePath
            && font.FaceIndex == current.FaceIndex);
        if (shown.Count > 0)
            list.SelectedIndex = System.Math.Max(0, at);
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

    private void Choose(int row)
    {
        if (row < 0 || row >= shown.Count)
            return;
        current = shown[row].ToChoice();
        Chosen?.Invoke(current);
    }

    private void DrawRow(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= shown.Count)
            return;
        var font = shown[e.Index];
        var isOn = (e.State & DrawItemState.Selected) != 0;
        using var back = new SolidBrush(isOn ? Theme.AccentSoft : Theme.Surface);
        e.Graphics.FillRectangle(back, e.Bounds);
        var name = new Rectangle(e.Bounds.X + 8, e.Bounds.Y + 4, e.Bounds.Width - 16, 20);
        TextRenderer.DrawText(e.Graphics, FontCatalog.NameOf(font) + NoteOn(font), Theme.Small, name, Theme.Muted,
            Painting.OneLine);
        var picture = new RectangleF(e.Bounds.X + 11, e.Bounds.Y + 27, e.Bounds.Width - 30, RowHeight - 35);
        shelf.Samples.Draw(e.Graphics, font.ToChoice(), sample, picture, Theme.Text, RedrawLater);
    }

    private static string NoteOn(InstalledFont font) =>
        font.Vietnamese == VietnameseSupport.None ? " (thiếu dấu tiếng Việt)" : "";

    private void RedrawLater()
    {
        if (!IsHandleCreated || IsDisposed)
            return;
        try
        {
            BeginInvoke(list.Invalidate);
        }
        catch (InvalidOperationException)
        {
            // The list closed in between.
        }
    }

    private sealed class SmoothList : ListBox
    {
        public SmoothList() => DoubleBuffered = true;
    }
}
