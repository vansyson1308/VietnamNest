#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Mockups;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages.Mockups;

/// <summary>What the mouse does on the photo.</summary>
internal enum MockupTool
{
    Wall,
    Sign,
    Cover,
}

/// <summary>A handle on the photo that can be dragged or nudged with the arrow keys.</summary>
internal enum MockupHandle
{
    None,
    Corner,
    Frame,
    RulerStart,
    RulerEnd,
    Ruler,
    SignCorner,
    Sign,
    Brush,
}

/// <summary>
/// The photo with the sign, and over it what can be dragged. Only shows; <see cref="MockupDesk"/> decides.
/// </summary>
internal sealed class MockupCanvas : Control
{
    private const int HandleRadius = 9;
    private const int HandleReach = 16;
    private const int LineReach = 8;
    private const int LoupeSize = 150;
    private const float LoupeZoom = 3;
    private const int GridLines = 4;

    private static readonly Color FrameColor = Color.FromArgb(0x2B, 0x8C, 0xE6);
    private static readonly Color RulerColor = Color.FromArgb(0xFF, 0x8A, 0x1F);
    private static readonly Color Back = Color.FromArgb(0x22, 0x28, 0x32);

    private readonly List<PixelPoint> stroke = [];
    private MockupDesk? desk;
    private Bitmap? picture;
    private MockupTool tool;
    private (MockupHandle Kind, int Index) held;
    private (MockupHandle Kind, int Index) chosen;
    private PixelPoint heldAt;
    private SignMockup? heldFrom;
    private double heldReach;
    private Point mouse;
    private bool isMouseOver;

    public MockupCanvas()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        BackColor = Back;
        AccessibleName = "Ảnh mặt tiền";
        AccessibleRole = AccessibleRole.Graphic;
    }

    public MockupDesk? Desk
    {
        get => desk;
        set
        {
            desk = value;
            chosen = held = default;
            Invalidate();
        }
    }

    public MockupTool Tool
    {
        get => tool;
        set
        {
            tool = value;
            chosen = value == MockupTool.Sign ? (MockupHandle.Sign, 0) : default;
            Invalidate();
        }
    }

    /// <summary>In pixels of the photo.</summary>
    public double BrushRadius { get; set; } = 20;
    public bool BrushKeepsAll { get; set; }

    /// <summary>The picture drawn last. Takes it over and lets go of the one before.</summary>
    public void Show(Bitmap? next)
    {
        if (!ReferenceEquals(picture, next))
            picture?.Dispose();
        picture = next;
        Invalidate();
    }

    /// <summary>Where the photo is on the control.</summary>
    internal RectangleF PhotoBox
    {
        get
        {
            if (desk is null || Width < 4 || Height < 4)
                return RectangleF.Empty;
            var (width, height) = ((float)desk.Mockup.PhotoWidth, (float)desk.Mockup.PhotoHeight);
            var scale = System.Math.Min(Width / width, Height / height);
            return new RectangleF((Width - width * scale) / 2, (Height - height * scale) / 2, width * scale,
                height * scale);
        }
    }

    private double ShownScale => PhotoBox.Width / (desk?.Mockup.PhotoWidth ?? 1);

    internal PointF ToScreen(PixelPoint at) => new((float)(PhotoBox.X + at.X * ShownScale),
        (float)(PhotoBox.Y + at.Y * ShownScale));

    internal PixelPoint ToPhoto(Point at) => new((at.X - PhotoBox.X) / ShownScale, (at.Y - PhotoBox.Y) / ShownScale);

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Back);
        if (desk is null)
            return;
        if (picture is not null)
        {
            graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.DrawImage(picture, PhotoBox);
        }
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.Default;
        switch (tool)
        {
            case MockupTool.Wall:
                PaintFrame(graphics);
                PaintRuler(graphics);
                PaintLoupe(graphics);
                break;
            case MockupTool.Sign:
                PaintSignBox(graphics);
                break;
            default:
                PaintBrush(graphics);
                break;
        }
        if (Focused && ShowFocusCues)
            Painting.FocusRing(graphics, ClientRectangle, isOnDark: true);
    }

    private void PaintFrame(Graphics graphics)
    {
        var corners = desk!.Mockup.Frame.Corners().Select(ToScreen).ToArray();
        using (var fill = new SolidBrush(Color.FromArgb(26, FrameColor)))
            graphics.FillPolygon(fill, corners);
        if (desk.View is { } view)
        {
            using var thin = new Pen(Color.FromArgb(150, Color.White), 1);
            for (var i = 1; i < GridLines; i++)
            {
                var (x, y) = (view.WidthMm * i / GridLines, view.HeightMm * i / GridLines);
                graphics.DrawLine(thin, ToScreen(view.Project(x, 0)), ToScreen(view.Project(x, view.HeightMm)));
                graphics.DrawLine(thin, ToScreen(view.Project(0, y)), ToScreen(view.Project(view.WidthMm, y)));
            }
        }
        Cased(graphics, FrameColor, 2.5f, pen => graphics.DrawPolygon(pen, corners));
        for (var i = 0; i < corners.Length; i++)
            PaintHandle(graphics, corners[i], FrameColor, chosen == (MockupHandle.Corner, i));
    }

    private void PaintRuler(Graphics graphics)
    {
        var ruler = desk!.Mockup.Ruler;
        var (from, to) = (ToScreen(ruler.From), ToScreen(ruler.To));
        Cased(graphics, RulerColor, 3, pen => graphics.DrawLine(pen, from, to));
        PaintHandle(graphics, from, RulerColor, chosen.Kind == MockupHandle.RulerStart);
        PaintHandle(graphics, to, RulerColor, chosen.Kind == MockupHandle.RulerEnd);
        var text = ruler.LengthMm is { } length ? $"{PriceText.Number(length, 0)} mm" : "dài bao nhiêu?";
        PaintTag(graphics, text, new PointF((from.X + to.X) / 2, (from.Y + to.Y) / 2 - 18), RulerColor);
    }

    private void PaintSignBox(Graphics graphics)
    {
        var corners = desk!.SignCorners().Select(ToScreen).ToArray();
        if (corners.Length == 0)
            return;
        using (var dark = new Pen(Color.FromArgb(120, Color.Black), 1))
            graphics.DrawPolygon(dark, corners);
        using (var dashed = new Pen(Color.White, 1) { DashPattern = [5, 4] })
            graphics.DrawPolygon(dashed, corners);
        for (var i = 0; i < corners.Length; i++)
            PaintHandle(graphics, corners[i], FrameColor, chosen == (MockupHandle.SignCorner, i));
        if (held.Kind is not (MockupHandle.Sign or MockupHandle.SignCorner))
            return;
        var (width, height) = desk.Size;
        PaintTag(graphics, MockupText.SizeOf(width, height), new PointF(corners.Average(corner => corner.X),
            corners.Min(corner => corner.Y) - 20), FrameColor);
    }

    private void PaintBrush(Graphics graphics)
    {
        var width = (float)(BrushRadius * 2 * ShownScale);
        if (stroke.Count > 0)
        {
            using var paint = new Pen(Color.FromArgb(120, RulerColor), width)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round,
            };
            var points = stroke.Select(ToScreen).ToList();
            if (points.Count == 1)
                points.Add(points[0] with { X = points[0].X + 0.1f });
            graphics.DrawLines(paint, points.ToArray());
        }
        if (isMouseOver)
        {
            var circle = new RectangleF(mouse.X - width / 2, mouse.Y - width / 2, width, width);
            Cased(graphics, Color.White, 1.5f, pen => graphics.DrawEllipse(pen, circle));
        }
    }

    /// <summary>A few times larger around the handle in hand, where the hand itself hides the corner.</summary>
    private void PaintLoupe(Graphics graphics)
    {
        if (picture is null || HeldPoint() is not { } at)
            return;
        var center = ToScreen(at);
        var toLeft = center.X > Width / 2f;
        var box = new RectangleF(toLeft ? Theme.Space : Width - LoupeSize - Theme.Space, Theme.Space, LoupeSize,
            LoupeSize);
        var share = picture.Width / (float)desk!.Mockup.PhotoWidth;
        var taken = (float)(LoupeSize / LoupeZoom / ShownScale * share);
        var source = new RectangleF((float)at.X * share - taken / 2, (float)at.Y * share - taken / 2, taken, taken);
        var state = graphics.Save();
        using (var round = new GraphicsPath())
        {
            round.AddEllipse(box);
            graphics.SetClip(round);
            graphics.Clear(Back);
            graphics.DrawImage(picture, box, source, GraphicsUnit.Pixel);
        }
        var middle = new PointF(box.X + LoupeSize / 2f, box.Y + LoupeSize / 2f);
        using (var cross = new Pen(held.Kind == MockupHandle.Corner ? FrameColor : RulerColor, 1.5f))
        {
            graphics.DrawLine(cross, middle.X, box.Top, middle.X, box.Bottom);
            graphics.DrawLine(cross, box.Left, middle.Y, box.Right, middle.Y);
        }
        graphics.Restore(state);
        using var rim = new Pen(Color.White, 3);
        graphics.DrawEllipse(rim, box);
    }

    private PixelPoint? HeldPoint() => held.Kind switch
    {
        MockupHandle.Corner => desk!.Mockup.Frame.Corners()[held.Index],
        MockupHandle.RulerStart => desk!.Mockup.Ruler.From,
        MockupHandle.RulerEnd => desk!.Mockup.Ruler.To,
        _ => null,
    };

    /// <summary>A line with a dark edge, to be seen on light and dark photos alike.</summary>
    private static void Cased(Graphics graphics, Color color, float width, Action<Pen> draw)
    {
        using var edge = new Pen(Color.FromArgb(110, Color.Black), width + 2) { LineJoin = LineJoin.Round };
        using var line = new Pen(color, width) { LineJoin = LineJoin.Round };
        draw(edge);
        draw(line);
    }

    private static void PaintHandle(Graphics graphics, PointF at, Color color, bool isChosen)
    {
        var box = new RectangleF(at.X - HandleRadius, at.Y - HandleRadius, HandleRadius * 2, HandleRadius * 2);
        using var fill = new SolidBrush(isChosen ? color : Color.White);
        graphics.FillEllipse(fill, box);
        Cased(graphics, isChosen ? Color.White : color, 3, pen => graphics.DrawEllipse(pen, box));
    }

    private static void PaintTag(Graphics graphics, string text, PointF middle, Color color)
    {
        var size = Painting.Measure(text, Theme.SmallBold);
        var box = new Rectangle((int)middle.X - size.Width / 2 - 8, (int)middle.Y - size.Height / 2 - 3,
            size.Width + 16, size.Height + 6);
        Painting.Box(graphics, box, Color.FromArgb(0x1A, 0x22, 0x30), color);
        TextRenderer.DrawText(graphics, text, Theme.SmallBold, box, Color.White,
            Painting.OneLine | TextFormatFlags.HorizontalCenter);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (desk is null || e.Button != MouseButtons.Left)
            return;
        Press(e.Location);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        mouse = e.Location;
        if (desk is null)
            return;
        if (held.Kind != MockupHandle.None)
            DragTo(e.Location);
        else
            Cursor = CursorFor(HandleAt(e.Location).Kind);
        if (tool == MockupTool.Cover)
            Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        Release();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture)
            Release();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        isMouseOver = true;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        isMouseOver = false;
        Invalidate();
    }

    protected override bool IsInputKey(Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var (dx, dy) = e.KeyCode switch
        {
            Keys.Left => (-1, 0),
            Keys.Right => (1, 0),
            Keys.Up => (0, -1),
            Keys.Down => (0, 1),
            _ => (0, 0),
        };
        if (desk is null || (dx, dy) == (0, 0))
            return;
        var step = e.Shift ? 10 : 1;
        Nudge(dx * step, dy * step);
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
            picture?.Dispose();
        base.Dispose(disposing);
    }

    internal void Press(Point at)
    {
        held = HandleAt(at);
        chosen = held;
        heldAt = ToPhoto(at);
        heldFrom = desk!.Mockup;
        if (held.Kind == MockupHandle.None)
            return;
        if (held.Kind == MockupHandle.Brush)
            stroke.Add(heldAt);
        else
            desk.StartDrag();
        heldReach = held.Kind == MockupHandle.SignCorner ? ReachOf(heldAt) : 0;
        Invalidate();
    }

    internal void DragTo(Point at)
    {
        var to = ToPhoto(at);
        var (dx, dy) = (to.X - heldAt.X, to.Y - heldAt.Y);
        switch (held.Kind)
        {
            case MockupHandle.Corner:
                desk!.MoveCorner(held.Index, to);
                break;
            case MockupHandle.Frame:
                desk!.MoveFrame(heldFrom!.Frame, dx, dy);
                break;
            case MockupHandle.RulerStart or MockupHandle.RulerEnd:
                desk!.MoveRulerEnd(held.Kind == MockupHandle.RulerStart, to);
                break;
            case MockupHandle.Ruler:
                desk!.MoveRuler(heldFrom!.Ruler, dx, dy);
                break;
            case MockupHandle.Sign when desk!.View is { } view:
                var (start, end) = (view.ToWall(heldAt), view.ToWall(to));
                desk.MoveSign(heldFrom!, end.X - start.X, end.Y - start.Y);
                break;
            case MockupHandle.SignCorner when heldReach > 0:
                desk!.ResizeSign(heldFrom!.Scale * ReachOf(to) / heldReach);
                break;
            case MockupHandle.Brush when to.DistanceTo(stroke[^1]) > BrushRadius / 4:
                stroke.Add(new PixelPoint(System.Math.Round(to.X, 1), System.Math.Round(to.Y, 1)));
                break;
        }
        Invalidate();
    }

    internal void Release()
    {
        if (held.Kind == MockupHandle.None)
            return;
        var wasBrush = held.Kind == MockupHandle.Brush;
        held = default;
        if (wasBrush)
        {
            desk!.AddCover(new CoverStroke([.. stroke], System.Math.Round(BrushRadius, 1), BrushKeepsAll));
            stroke.Clear();
        }
        else
        {
            desk!.EndDrag();
        }
        Invalidate();
    }

    /// <summary>One pixel of the photo for a corner or the ruler, ten millimeters for the sign.</summary>
    private void Nudge(int dx, int dy)
    {
        var mockup = desk!.Mockup;
        switch (chosen.Kind)
        {
            case MockupHandle.Corner:
                var corner = mockup.Frame.Corners()[chosen.Index];
                desk.MoveCorner(chosen.Index, new PixelPoint(corner.X + dx, corner.Y + dy));
                break;
            case MockupHandle.RulerStart or MockupHandle.RulerEnd:
                var isStart = chosen.Kind == MockupHandle.RulerStart;
                var end = isStart ? mockup.Ruler.From : mockup.Ruler.To;
                desk.MoveRulerEnd(isStart, new PixelPoint(end.X + dx, end.Y + dy));
                break;
            case MockupHandle.Sign or MockupHandle.SignCorner:
                desk.MoveSign(mockup, dx * 10, -dy * 10);
                break;
        }
    }

    /// <summary>How far a place is from the middle of the sign, in millimeters on the wall.</summary>
    private double ReachOf(PixelPoint at)
    {
        if (desk!.View is not { } view)
            return 0;
        var (x, y) = view.ToWall(at);
        return System.Math.Sqrt(System.Math.Pow(x - desk.Mockup.CenterX * view.WidthMm, 2)
            + System.Math.Pow(y - desk.Mockup.CenterY * view.HeightMm, 2));
    }

    private (MockupHandle Kind, int Index) HandleAt(Point at)
    {
        if (tool == MockupTool.Cover)
            return PhotoBox.Contains(at) ? (MockupHandle.Brush, 0) : default;
        if (tool == MockupTool.Sign)
        {
            var corners = desk!.SignCorners().Select(ToScreen).ToList();
            var corner = corners.FindIndex(point => Distance(point, at) < HandleReach);
            if (corner >= 0)
                return (MockupHandle.SignCorner, corner);
            return corners.Count > 0 && Holds(corners, at) ? (MockupHandle.Sign, 0) : default;
        }
        var ruler = desk!.Mockup.Ruler;
        var (from, to) = (ToScreen(ruler.From), ToScreen(ruler.To));
        var frame = desk.Mockup.Frame.Corners().Select(ToScreen).ToList();
        var nearest = frame.FindIndex(point => Distance(point, at) < HandleReach);
        if (nearest >= 0)
            return (MockupHandle.Corner, nearest);
        if (Distance(from, at) < HandleReach)
            return (MockupHandle.RulerStart, 0);
        if (Distance(to, at) < HandleReach)
            return (MockupHandle.RulerEnd, 0);
        if (IsOnLine(from, to, at))
            return (MockupHandle.Ruler, 0);
        return Holds(frame, at) ? (MockupHandle.Frame, 0) : default;
    }

    private static Cursor CursorFor(MockupHandle kind) => kind switch
    {
        MockupHandle.None => Cursors.Default,
        MockupHandle.Brush => Cursors.Cross,
        MockupHandle.Frame or MockupHandle.Ruler or MockupHandle.Sign => Cursors.SizeAll,
        _ => Cursors.Hand,
    };

    private static double Distance(PointF a, PointF b) =>
        System.Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static bool IsOnLine(PointF a, PointF b, PointF at)
    {
        var length = Distance(a, b);
        var off = System.Math.Abs((b.X - a.X) * (at.Y - a.Y) - (b.Y - a.Y) * (at.X - a.X)) / System.Math.Max(1, length);
        return off < LineReach && Distance(a, at) < length && Distance(b, at) < length;
    }

    private static bool Holds(IReadOnlyList<PointF> corners, Point at)
    {
        using var path = new GraphicsPath();
        path.AddPolygon(corners.ToArray());
        return path.IsVisible(at);
    }
}
