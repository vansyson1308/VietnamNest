#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Controls;

/// <summary>What the shop should know, worst first, each with its icon and color. As high as its texts.</summary>
internal sealed class NoticeList : Control
{
    private const int RowPadding = 10;
    private const int IconSize = 18;

    private IReadOnlyList<Notice> notices = [];
    private int hot = -1;

    public NoticeList()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        Font = Theme.Small;
        Margin = new Padding(0);
        Size = new Size(200, 0);
        AccessibleRole = AccessibleRole.List;
    }

    /// <summary>Raised when a notice about certain letters is clicked.</summary>
    public event Action<Notice>? NoticeClicked;

    public IReadOnlyList<Notice> Notices => notices;

    public void Show(IReadOnlyList<Notice> shown)
    {
        notices = shown.OrderByDescending(notice => notice.Level).ToList();
        // The mouse may rest where there is no notice any more.
        hot = -1;
        AccessibleName = string.Join(" ", notices.Select(notice => notice.Text));
        FitHeight();
        Visible = notices.Count > 0;
        Invalidate();
    }

    public override Size GetPreferredSize(Size proposedSize) => new(Width, TotalHeight());

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        FitHeight();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Painting.Behind(this));
        var top = 0;
        for (var i = 0; i < notices.Count; i++)
        {
            var (icon, color, soft) = LookOf(notices[i].Level);
            var box = new Rectangle(0, top, Width, RowHeight(notices[i]));
            Painting.Box(graphics, box, soft, i == hot ? color : Color.Transparent);
            Icons.Draw(graphics, icon, new RectangleF(RowPadding, top + RowPadding, IconSize, IconSize), color);
            TextRenderer.DrawText(graphics, notices[i].Text, Font, TextBox(box), Theme.Text, Painting.Wrapped);
            top += box.Height + Theme.Gap;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var at = IndexAt(e.Y);
        var next = at >= 0 && notices[at].Glyphs.Count > 0 && NoticeClicked is not null ? at : -1;
        if (next == hot)
            return;
        hot = next;
        Cursor = hot >= 0 ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hot = -1;
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (hot >= 0)
            NoticeClicked?.Invoke(notices[hot]);
    }

    private static (IconKind Icon, Color Color, Color Soft) LookOf(NoticeLevel level) => level switch
    {
        NoticeLevel.Problem => (IconKind.Problem, Theme.Problem, Theme.ProblemSoft),
        NoticeLevel.Warning => (IconKind.Warning, Theme.Warning, Theme.WarningSoft),
        _ => (IconKind.Info, Theme.Accent, Theme.AccentSoft),
    };

    private static Rectangle TextBox(Rectangle row)
    {
        var left = row.Left + RowPadding + IconSize + Theme.Gap;
        return new Rectangle(left, row.Top + RowPadding, row.Right - left - RowPadding, row.Height - RowPadding * 2);
    }

    private int RowHeight(Notice notice)
    {
        var width = TextBox(new Rectangle(0, 0, Width, 100)).Width;
        return System.Math.Max(IconSize, Painting.Measure(notice.Text, Font, width).Height) + RowPadding * 2;
    }

    private int TotalHeight() => notices.Count == 0
        ? 0
        : notices.Sum(RowHeight) + (notices.Count - 1) * Theme.Gap;

    private void FitHeight()
    {
        var height = TotalHeight();
        if (Height != height && Dock is DockStyle.None or DockStyle.Top or DockStyle.Bottom)
            Height = height;
    }

    private int IndexAt(int y)
    {
        var top = 0;
        for (var i = 0; i < notices.Count; i++)
        {
            var height = RowHeight(notices[i]);
            if (y >= top && y < top + height)
                return i;
            top += height + Theme.Gap;
        }
        return -1;
    }
}
