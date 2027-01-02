#nullable enable
using System.Drawing;
using System.Windows.Forms;
using Region = VietnamNest.Shop.Shapes.Region;

namespace OpenNest.Product.Controls;

/// <summary>A still picture of a shape, as large as it goes.</summary>
internal sealed class ShapeThumbnail : Control
{
    private Region? shape;

    public ShapeThumbnail()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        AccessibleRole = AccessibleRole.Graphic;
        Margin = new Padding(0);
    }

    public void Show(Region shown)
    {
        shape = shown;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Painting.Behind(this));
        Painting.Box(e.Graphics, ClientRectangle, Theme.Page, Color.Transparent);
        if (shape is null)
            return;
        ShapePainter.DrawThumbnail(e.Graphics, shape, Rectangle.Inflate(ClientRectangle, -14, -12), Theme.Accent,
            Theme.Accent);
    }
}
