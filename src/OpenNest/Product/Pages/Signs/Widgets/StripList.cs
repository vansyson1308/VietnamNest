#nullable enable
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Model;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Signs.Widgets;

/// <summary>The sides of every letter laid flat, to one scale, with a tick at each bend.</summary>
internal sealed class StripList : Panel
{
    private readonly StripRows rows = new() { Dock = DockStyle.Top };

    public StripList()
    {
        AutoScroll = true;
        BackColor = Theme.Surface;
        Padding = new Padding(Theme.Space);
        Controls.Add(rows);
    }

    public void Show(IReadOnlyList<ReturnStrip> strips, int? glyph) => rows.Show(strips, glyph);

    private sealed class StripRows : Control
    {
        private const int RowHeight = 50;
        private const int BarHeight = 14;

        private IReadOnlyList<StripLine> lines = [];

        public StripRows() => SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        public void Show(IReadOnlyList<ReturnStrip> strips, int? glyph)
        {
            lines = StripLine.Of(strips, glyph);
            AccessibleName = $"{lines.Count} loại thành chữ";
            Height = System.Math.Max(1, lines.Count) * RowHeight;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var graphics = e.Graphics;
            graphics.Clear(Theme.Surface);
            if (lines.Count == 0)
            {
                TextRenderer.DrawText(graphics, "Kiểu chữ này không có thành.", Theme.Body, ClientRectangle,
                    Theme.Muted, Painting.OneLine);
                return;
            }
            var longest = lines.Max(line => line.Strip.LengthMm);
            for (var i = 0; i < lines.Count; i++)
                DrawRow(graphics, lines[i], i * RowHeight, longest);
        }

        private void DrawRow(Graphics graphics, StripLine line, int top, double longest)
        {
            var text = new Rectangle(0, top, Width, Theme.Small.Height + 4);
            TextRenderer.DrawText(graphics, line.Size, Theme.SmallBold, text, Theme.Text,
                Painting.OneLine | TextFormatFlags.Right);
            var room = Width - Painting.Measure(line.Size, Theme.SmallBold).Width - Theme.Gap;
            TextRenderer.DrawText(graphics, line.Name, Theme.Small, text with { Width = room },
                line.IsPicked ? Theme.Accent : Theme.Text, Painting.OneLine);
            var scale = (Width - 2) / longest;
            var length = System.Math.Max(4, (int)(line.Strip.LengthMm * scale));
            var bar = new Rectangle(0, text.Bottom + 2, length, BarHeight);
            using var fill = new SolidBrush(line.IsPicked ? Theme.AccentSoft : Theme.Sunken);
            using var edge = new Pen(line.IsPicked ? Theme.Accent : Theme.FieldBorder);
            using var bend = new Pen(Theme.Warning);
            graphics.FillRectangle(fill, bar);
            graphics.DrawRectangle(edge, bar);
            foreach (var at in line.Strip.Bends.Select(item => (float)(item.AtMm * scale)))
                graphics.DrawLine(bend, at, bar.Top + 1, at, bar.Bottom - 1);
        }
    }
}
