#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using Clipper2Lib;
using Region = VietnamNest.Shop.Shapes.Region;

namespace OpenNest.Product.Controls;

/// <summary>One area or set of lines to draw, in millimeters with Y up. Later ones are drawn on top.</summary>
internal sealed record ViewShape
{
    /// <summary>The filled area, or null for <see cref="Lines"/> only.</summary>
    public Region? Area { get; init; }
    public PathsD? Lines { get; init; }
    public bool LinesAreClosed { get; init; }
    public Color Fill { get; init; } = Color.Transparent;
    public Color Line { get; init; } = Theme.Text;
    public float LineWidth { get; init; } = 1;

    /// <summary>What a click on it hands back; null makes it scenery.</summary>
    public object? Tag { get; init; }
}

/// <summary>
/// Shows shapes at true proportion: the wheel zooms at the mouse, dragging moves, a double click fits
/// everything, a click picks a shape. Keys: + and - zoom, 0 fits, arrows move.
/// </summary>
internal sealed class ShapeView : Control
{
    private const double ZoomStep = 1.2;
    private const double Margins = 24;
    private const int DragFrom = 4;

    private IReadOnlyList<ViewShape> shapes = [];
    private List<GraphicsPath?> paths = [];
    private RectD extent;
    private ViewMap map = new(1, 0, 0);
    private ViewMap pathsMap;
    private bool isFitted = true;
    private bool isDragging;
    private Point pressedAt;
    private Point lastAt;
    private object? selectedTag;
    private string emptyText = "";

    public ShapeView()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Theme.Surface;
        TabStop = true;
        Font = Theme.Small;
        Margin = new Padding(0);
        AccessibleRole = AccessibleRole.Graphic;
    }

    /// <summary>A click on a shape with a tag, or null for a click beside them all.</summary>
    public event Action<object?>? ShapeClicked;

    /// <summary>Draws over the shapes: dimensions, names, LED dots.</summary>
    public event Action<Graphics, ViewMap>? PaintOver;

    /// <summary>Shown in the middle while there is nothing to draw.</summary>
    public string EmptyText
    {
        get => emptyText;
        set
        {
            emptyText = value;
            Invalidate();
        }
    }

    /// <summary>Drawn with the accent outline.</summary>
    public object? SelectedTag
    {
        get => selectedTag;
        set
        {
            selectedTag = value;
            Invalidate();
        }
    }

    public ViewMap Map => map;

    /// <summary>
    /// Replaces the picture. The view fits it unless the person has zoomed or moved and
    /// <paramref name="keepView"/> is true.
    /// </summary>
    /// <param name="marginMm">Room around the shapes for what <see cref="PaintOver"/> draws.</param>
    public void Show(IReadOnlyList<ViewShape> shown, bool keepView = true, double marginMm = 0)
    {
        shapes = shown;
        ClearPaths();
        extent = ExtentOf(shown, marginMm);
        if (isFitted || !keepView)
            Fit();
        Invalidate();
    }

    public void Fit()
    {
        isFitted = true;
        if (extent.right <= extent.left || Width < 10 || Height < 10)
            return;
        map = ViewMap.Fit(extent, new RectangleF((float)Margins, (float)Margins,
            (float)System.Math.Max(10, Width - Margins * 2), (float)System.Math.Max(10, Height - Margins * 2)));
        Invalidate();
    }

    /// <summary>Brings one area to the middle, with some room around it.</summary>
    public void ZoomTo(RectD area)
    {
        var room = System.Math.Max(area.right - area.left, area.bottom - area.top) * 0.5 + 1;
        map = ViewMap.Fit(new RectD(area.left - room, area.top - room, area.right + room, area.bottom + room),
            ClientRectangle);
        isFitted = false;
        Invalidate();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (isFitted)
            Fit();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(BackColor);
        if (shapes.Count == 0)
        {
            TextRenderer.DrawText(graphics, emptyText, Theme.Body, ClientRectangle, Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | Painting.Wrapped);
        }
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        RefreshPaths();
        for (var i = 0; i < shapes.Count; i++)
            DrawShape(graphics, shapes[i], paths[i]);
        PaintOver?.Invoke(graphics, map);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Painting.Box(graphics, ClientRectangle, Color.Transparent, Focused ? Theme.Accent : Theme.Border);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        ZoomBy(e.Delta > 0 ? ZoomStep : 1 / ZoomStep, e.Location);
        if (e is HandledMouseEventArgs handled)
            handled.Handled = true;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        pressedAt = lastAt = e.Location;
        isDragging = false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (e.Button == MouseButtons.None)
            return;
        isDragging |= System.Math.Abs(e.X - pressedAt.X) + System.Math.Abs(e.Y - pressedAt.Y) > DragFrom;
        if (!isDragging)
            return;
        MoveBy(e.X - lastAt.X, e.Y - lastAt.Y);
        lastAt = e.Location;
        Cursor = Cursors.SizeAll;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        Cursor = Cursors.Default;
        if (!isDragging && e.Button == MouseButtons.Left)
            ShapeClicked?.Invoke(TagAt(e.Location));
        isDragging = false;
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        Fit();
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var center = new Point(Width / 2, Height / 2);
        switch (e.KeyCode)
        {
            case Keys.Add or Keys.Oemplus:
                ZoomBy(ZoomStep, center);
                break;
            case Keys.Subtract or Keys.OemMinus:
                ZoomBy(1 / ZoomStep, center);
                break;
            case Keys.D0 or Keys.NumPad0:
                Fit();
                break;
            case Keys.Left or Keys.Right:
                MoveBy(e.KeyCode == Keys.Left ? 40 : -40, 0);
                break;
            case Keys.Up or Keys.Down:
                MoveBy(0, e.KeyCode == Keys.Up ? 40 : -40);
                break;
            default:
                return;
        }
        e.Handled = true;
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

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            ClearPaths();
        base.Dispose(disposing);
    }

    private void ZoomBy(double factor, Point around)
    {
        var smallest = ViewMap.Fit(extent, ClientRectangle).Scale / 20;
        if (map.Scale * factor < smallest || map.Scale * factor > 200)
            return;
        map = map.Zoom(factor, around);
        isFitted = false;
        Invalidate();
    }

    private void MoveBy(int dx, int dy)
    {
        map = map.Pan(dx, dy);
        isFitted = false;
        Invalidate();
    }

    private object? TagAt(Point point)
    {
        var at = map.ToWorld(point);
        return shapes.LastOrDefault(shape => shape.Tag is not null && shape.Area is { } area
            && at.x >= area.MinX && at.x <= area.MaxX && at.y >= area.MinY && at.y <= area.MaxY
            && area.Contains(at.x, at.y))?.Tag;
    }

    private void DrawShape(Graphics graphics, ViewShape shape, GraphicsPath? path)
    {
        if (path is null)
            return;
        if (shape.Area is not null && shape.Fill.A > 0)
        {
            using var brush = new SolidBrush(shape.Fill);
            graphics.FillPath(brush, path);
        }
        var isSelected = shape.Tag is not null && Equals(shape.Tag, selectedTag);
        if (!isSelected && shape.Line.A == 0)
            return;
        using var pen = new Pen(isSelected ? Theme.Warning : shape.Line, isSelected ? 2.5f : shape.LineWidth)
        {
            LineJoin = LineJoin.Round,
        };
        graphics.DrawPath(pen, path);
    }

    /// <summary>Outlines are turned into screen points once per view, not on every paint.</summary>
    private void RefreshPaths()
    {
        if (paths.Count == shapes.Count && pathsMap == map)
            return;
        ClearPaths();
        pathsMap = map;
        foreach (var shape in shapes)
        {
            var lines = shape.Area?.Paths ?? shape.Lines;
            paths.Add(lines is null ? null
                : ShapePainter.ToPath(lines, map, shape.Area is not null || shape.LinesAreClosed));
        }
    }

    private void ClearPaths()
    {
        foreach (var path in paths)
            path?.Dispose();
        paths = [];
    }

    private static RectD ExtentOf(IReadOnlyList<ViewShape> shown, double margin)
    {
        var boxes = shown.Select(shape => shape.Area is { IsEmpty: false } area ? area.Bounds
                : shape.Lines is { Count: > 0 } lines ? Clipper.GetBounds(lines) : default)
            .Where(box => box.right > box.left || box.bottom > box.top).ToList();
        return boxes.Count == 0
            ? default
            : new RectD(boxes.Min(box => box.left) - margin, boxes.Min(box => box.top) - margin,
                boxes.Max(box => box.right) + margin, boxes.Max(box => box.bottom) + margin);
    }
}
