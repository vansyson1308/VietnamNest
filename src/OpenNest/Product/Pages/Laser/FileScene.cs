#nullable enable
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using Clipper2Lib;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Importing;
using VietnamNest.Shop.LaserQuotes;

namespace OpenNest.Product.Pages.Laser;

/// <summary>Turns a customer's file into shapes to show: as it will be cut, or as it came in.</summary>
internal static class FileScene
{
    private const int MarkerRadius = 9;

    /// <summary>Blue is cut, green is engraved, red closes no shape and is left out.</summary>
    public static IReadOnlyList<ViewShape> After(ImportedDrawing drawing)
    {
        var shapes = drawing.Pieces.Select(piece => new ViewShape
        {
            Area = piece.Shape,
            Fill = Color.FromArgb(50, Theme.Accent),
            Line = Theme.Accent,
            LineWidth = 1.3f,
        }).ToList();
        shapes.AddRange(Marks(drawing.Marks));
        if (drawing.OpenPaths.Count > 0)
            shapes.Add(LinesOf(drawing.OpenPaths.Select(path => path.Points), false, Theme.Problem, 2));
        return shapes;
    }

    public static IReadOnlyList<ViewShape> Before(ImportedDrawing drawing) =>
        new[] { true, false }.Select(closed => LinesOf(drawing.Before.Where(path => path.Closed == closed)
            .Select(path => path.Points), closed, Theme.Text, 1.2f)).Where(shape => shape.Lines!.Count > 0).ToList();

    /// <summary>For an order opened again, whose files are gone: its pieces next to each other.</summary>
    public static IReadOnlyList<ViewShape> Pieces(IReadOnlyList<LaserRow> rows)
    {
        var shapes = new List<ViewShape>();
        var left = 0.0;
        foreach (var row in rows)
        {
            shapes.Add(new ViewShape
            {
                Area = row.Shape.Move(left - row.Shape.MinX, -row.Shape.MinY),
                Fill = Color.FromArgb(50, Theme.Accent),
                Line = Theme.Accent,
                LineWidth = 1.3f,
            });
            left += row.Shape.Width * 1.1;
        }
        return shapes;
    }

    /// <summary>A ring at every place that needs a look; the chosen one is filled.</summary>
    public static void DrawMarkers(Graphics graphics, ViewMap map, IEnumerable<FileIssue> issues, FileIssue? chosen)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        foreach (var issue in issues.Where(issue => issue.X is not null && issue.Y is not null))
        {
            var at = map.ToScreen(issue.X!.Value, issue.Y!.Value);
            var box = new RectangleF(at.X - MarkerRadius, at.Y - MarkerRadius, MarkerRadius * 2, MarkerRadius * 2);
            var color = issue.Fixed ? Theme.Good : issue.Level == VietnamNest.Shop.Signs.NoticeLevel.Problem
                ? Theme.Problem
                : Theme.Warning;
            if (issue == chosen)
            {
                using var fill = new SolidBrush(Color.FromArgb(70, color));
                graphics.FillEllipse(fill, box);
            }
            using var pen = new Pen(color, issue == chosen ? 3 : 2);
            graphics.DrawEllipse(pen, box);
        }
    }

    /// <summary>The part of the drawing round one issue, large enough to tell where it is.</summary>
    public static RectD Around(FileIssue issue, ImportedDrawing drawing)
    {
        var reach = System.Math.Max(2, System.Math.Max(drawing.WidthMm, drawing.HeightMm) * 0.04);
        var (x, y) = (issue.X!.Value, issue.Y!.Value);
        return new RectD(x - reach, y - reach, x + reach, y + reach);
    }

    private static IEnumerable<ViewShape> Marks(IReadOnlyList<MarkPath> marks) =>
        new[] { true, false }.Select(closed => LinesOf(marks.Where(mark => mark.Closed == closed)
            .Select(mark => mark.Points), closed, Theme.Good, 1.3f)).Where(shape => shape.Lines!.Count > 0);

    private static ViewShape LinesOf(IEnumerable<PathD> paths, bool closed, Color color, float width) => new()
    {
        Lines = new PathsD(paths),
        LinesAreClosed = closed,
        Line = color,
        LineWidth = width,
    };
}
