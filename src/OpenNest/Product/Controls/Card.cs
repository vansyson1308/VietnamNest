#nullable enable
using System.Drawing;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>A white panel with a thin border that groups what belongs together.</summary>
internal class Card : Panel
{
    private Color fill = Theme.Surface;
    private Color border = Theme.Border;

    public Card()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        BackColor = fill;
        Padding = new Padding(Theme.Space);
        Margin = new Padding(0, 0, 0, Theme.Space);
    }

    /// <summary>The card's own color; labels inside follow it.</summary>
    public Color Fill
    {
        get => fill;
        set
        {
            fill = value;
            BackColor = value;
        }
    }

    public Color Border
    {
        get => border;
        set
        {
            border = value;
            Invalidate();
        }
    }

    /// <summary>
    /// A card that sizes itself is as high as its one child needs at the card's width; a plain panel would
    /// not know that texts wrap.
    /// </summary>
    public override Size GetPreferredSize(Size proposedSize)
    {
        if (!AutoSize || Controls.Count != 1)
            return base.GetPreferredSize(proposedSize);
        var width = proposedSize.Width > Padding.Horizontal && proposedSize.Width < short.MaxValue
            ? proposedSize.Width
            : Width;
        var inside = Controls[0].GetPreferredSize(new Size(width - Padding.Horizontal, 0));
        return new Size(width, inside.Height + Padding.Vertical);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Painting.Behind(this));
        Painting.Box(e.Graphics, ClientRectangle, fill, border);
    }
}
