#nullable enable
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using OpenNest.Product.Controls;

namespace OpenNest.Product.Pages.Laser;

/// <summary>What the page shows before there is a file: where to drop them, and what they may be.</summary>
internal sealed class LaserDropZone : Control
{
    private const int IconSize = 56;
    private const string Headline = "Kéo file khách gửi vào đây";
    private const string Kinds = "DXF, DWG, SVG, PDF, AI. Thả nhiều file hoặc cả thư mục một lúc.";
    private const string Outcome = "App đo mét cắt, đếm lỗ, tính cân nặng, số tấm và ra báo giá.";

    private readonly PrimaryButton choose = new("Chọn file", IconKind.Folder);
    private bool isHot;

    public LaserDropZone()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Page;
        Controls.Add(choose);
        choose.Click += (_, _) => ChooseRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? ChooseRequested;

    /// <summary>True while files are held over the page.</summary>
    public bool IsHot
    {
        get => isHot;
        set
        {
            if (isHot == value)
                return;
            isHot = value;
            BackColor = value ? Theme.AccentSoft : Theme.Page;
            Invalidate();
        }
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        choose.Location = new Point((Width - choose.Width) / 2, TopOfText() + 104);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Theme.Page);
        var frame = new Rectangle(0, 0, Width, Height);
        Painting.Box(graphics, frame, isHot ? Theme.AccentSoft : Theme.Surface, Color.Transparent);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var pen = new Pen(isHot ? Theme.Accent : Theme.FieldBorder, 1.5f) { DashPattern = [5, 4] })
        using (var border = Painting.Rounded(new RectangleF(1, 1, Width - 3, Height - 3), Theme.Radius))
            graphics.DrawPath(pen, border);

        var top = TopOfText();
        Icons.Draw(graphics, IconKind.Import,
            new RectangleF((Width - IconSize) / 2f, top - IconSize - Theme.Space, IconSize, IconSize), Theme.Accent);
        Line(graphics, Headline, Theme.Title, Theme.Text, top, 36);
        Line(graphics, Kinds, Theme.Body, Theme.Muted, top + 42, 24);
        Line(graphics, Outcome, Theme.Body, Theme.Muted, top + 66, 24);
    }

    private int TopOfText() => System.Math.Max(IconSize + Theme.Wide * 2, Height / 2 - 60);

    private void Line(Graphics graphics, string text, Font font, Color color, int top, int height) =>
        TextRenderer.DrawText(graphics, text, font, new Rectangle(Theme.Space, top, Width - Theme.Space * 2, height),
            color, Painting.OneLine | TextFormatFlags.HorizontalCenter);
}
