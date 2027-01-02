#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>A name at the left and an amount at the right.</summary>
internal sealed record AmountRow(string Text, string Amount)
{
    public Color Color { get; init; } = Theme.Text;

    /// <summary>Larger, for the number the rest leads to.</summary>
    public bool IsTotal { get; init; }

    /// <summary>A gray line under the amount, such as what it was before.</summary>
    public string Detail { get; init; } = "";

    /// <summary>A thin line above it.</summary>
    public bool StartsGroup { get; init; }
}

/// <summary>Names and amounts under each other, as at the end of a bill. As high as its rows.</summary>
internal sealed class AmountRows : Control
{
    private const int RowHeight = 24;
    private const int TotalHeight = 38;
    private const int GroupGap = 9;
    private const int DetailHeight = 20;

    private IReadOnlyList<AmountRow> rows = [];

    public AmountRows()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        Margin = new Padding(0);
        Height = 0;
    }

    public void Show(IEnumerable<AmountRow> shown)
    {
        rows = shown.ToList();
        Height = rows.Sum(HeightOf);
        AccessibleName = string.Join(", ", rows.Select(row => $"{row.Text} {row.Amount} {row.Detail}".TrimEnd()));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Painting.Behind(this));
        using var pen = new Pen(Theme.Border);
        var top = 0;
        foreach (var row in rows)
        {
            if (row.StartsGroup)
            {
                graphics.DrawLine(pen, 0, top + GroupGap / 2, Width, top + GroupGap / 2);
                top += GroupGap;
            }
            var height = row.IsTotal ? TotalHeight : RowHeight;
            DrawRow(graphics, row, top, height);
            top += height;
            if (row.Detail.Length == 0)
                continue;
            TextRenderer.DrawText(graphics, row.Detail, Theme.Small, new Rectangle(0, top - 4, Width + 3, DetailHeight),
                Theme.Warning, Painting.OneLine | TextFormatFlags.Right);
            top += DetailHeight;
        }
    }

    private void DrawRow(Graphics graphics, AmountRow row, int top, int height)
    {
        var (textFont, amountFont) = row.IsTotal ? (Theme.BodyBold, Theme.Section) : (Theme.Small, Theme.SmallBold);
        var width = row.Amount.Length == 0 ? 0 : Painting.Measure(row.Amount, amountFont).Width;
        TextRenderer.DrawText(graphics, row.Text, textFont,
            new Rectangle(-3, top, System.Math.Max(0, Width - width - Theme.Gap), height), row.Color, Painting.OneLine);
        TextRenderer.DrawText(graphics, row.Amount, amountFont, new Rectangle(Width - width, top, width + 3, height),
            row.Color, Painting.OneLine | TextFormatFlags.Right);
    }

    private static int HeightOf(AmountRow row) =>
        (row.IsTotal ? TotalHeight : RowHeight) + (row.StartsGroup ? GroupGap : 0)
        + (row.Detail.Length > 0 ? DetailHeight : 0);
}
