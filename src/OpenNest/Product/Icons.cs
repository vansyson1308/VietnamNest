#nullable enable
using System.Drawing;
using System.Drawing.Drawing2D;

namespace OpenNest.Product;

internal enum IconKind
{
    Home,
    Sign,
    Laser,
    Orders,
    Offcuts,
    Prices,
    Shop,
    Advanced,
    Help,
    About,
    Add,
    Search,
    Print,
    Copy,
    Trash,
    Edit,
    Check,
    Warning,
    Info,
    Problem,
    Close,
    Down,
    Right,
    Folder,
    Save,
    Import,
    Export,
    Undo,
    Calendar,
    Fit,
    Photo,
}

/// <summary>Line icons on a 20 by 20 grid, all with the same round 1.7 stroke.</summary>
internal static class Icons
{
    private const float Grid = 20;
    private const float Stroke = 1.7f;

    public static void Draw(Graphics graphics, IconKind icon, RectangleF box, Color color)
    {
        var state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.TranslateTransform(box.X, box.Y);
        graphics.ScaleTransform(box.Width / Grid, box.Height / Grid);
        using var pen = new Pen(color, Stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
        using var path = Outline(icon);
        graphics.DrawPath(pen, path);
        graphics.Restore(state);
    }

    public static Bitmap ToBitmap(IconKind icon, int size, Color color)
    {
        var bitmap = new Bitmap(size, size);
        using var graphics = Graphics.FromImage(bitmap);
        Draw(graphics, icon, new RectangleF(0, 0, size, size), color);
        return bitmap;
    }

    private static GraphicsPath Outline(IconKind icon) => icon switch
    {
        IconKind.Home =>
            Lines([3, 9, 10, 3, 17, 9], [5, 8, 5, 17, 15, 17, 15, 8], [8.5f, 17, 8.5f, 12, 11.5f, 12, 11.5f, 17]),
        IconKind.Sign => Lines([2.5f, 16.5f, 7.5f, 4, 12.5f, 16.5f], [4.3f, 12, 10.7f, 12],
            [13.5f, 5.5f, 17.5f, 3.5f, 17.5f, 14.5f, 13, 16.5f]),
        IconKind.Laser => With(Lines([10, 2.5f, 10, 8], [7, 2.5f, 13, 2.5f], [3, 17, 17, 17], [10, 11, 10, 13.5f],
            [6, 12.5f, 7.5f, 14], [14, 12.5f, 12.5f, 14]), Circle(10, 9.5f, 0.6f)),
        IconKind.Orders => Lines([5, 2.5f, 15, 2.5f, 15, 17.5f, 5, 17.5f, 5, 2.5f], [8, 7, 12, 7], [8, 10, 12, 10],
            [8, 13, 10.5f, 13]),
        IconKind.Offcuts => Lines([3, 3.5f, 17, 3.5f, 17, 9, 10.5f, 9, 10.5f, 16.5f, 3, 16.5f, 3, 3.5f],
            [13.5f, 12.5f, 17, 12.5f, 17, 16.5f, 13.5f, 16.5f, 13.5f, 12.5f]),
        IconKind.Prices =>
            With(Lines([3, 3, 10, 3, 17.3f, 10.3f, 10.3f, 17.3f, 3, 10, 3, 3]), Circle(6.8f, 6.8f, 1.1f)),
        IconKind.Shop => Lines([3, 8, 4.5f, 3, 15.5f, 3, 17, 8, 3, 8], [4.5f, 8, 4.5f, 17, 15.5f, 17, 15.5f, 8],
            [8, 17, 8, 12, 12, 12, 12, 17]),
        IconKind.Advanced => Lines([3, 3, 17, 3, 17, 17, 3, 17, 3, 3], [3, 10, 11, 10], [11, 3, 11, 17],
            [11, 13.5f, 17, 13.5f]),
        IconKind.Help => With(Lines([10, 11.6f, 10, 11, 12, 9.2f, 12.2f, 7.6f, 11, 6.2f, 9, 6.2f, 7.8f, 7.6f],
            [10, 14.1f, 10, 14.2f]), Circle(10, 10, 7.5f)),
        IconKind.About or IconKind.Info => With(Lines([10, 9.2f, 10, 14], [10, 6.1f, 10, 6.2f]), Circle(10, 10, 7.5f)),
        IconKind.Add => Lines([10, 4, 10, 16], [4, 10, 16, 10]),
        IconKind.Search => With(Lines([12.8f, 12.8f, 17, 17]), Circle(8.5f, 8.5f, 5.5f)),
        IconKind.Print => Lines([5.5f, 7, 5.5f, 2.5f, 14.5f, 2.5f, 14.5f, 7],
            [5.5f, 14, 2.5f, 14, 2.5f, 7, 17.5f, 7, 17.5f, 14, 14.5f, 14],
            [5.5f, 11, 14.5f, 11, 14.5f, 17.5f, 5.5f, 17.5f, 5.5f, 11]),
        IconKind.Copy => Lines([7, 7, 17, 7, 17, 17, 7, 17, 7, 7], [13, 7, 13, 3, 3, 3, 3, 13, 7, 13]),
        IconKind.Trash => Lines([3, 5.5f, 17, 5.5f], [7.5f, 5.5f, 7.5f, 3, 12.5f, 3, 12.5f, 5.5f],
            [5, 5.5f, 5.8f, 17, 14.2f, 17, 15, 5.5f], [8.5f, 9, 8.5f, 13.5f], [11.5f, 9, 11.5f, 13.5f]),
        IconKind.Edit =>
            Lines([3, 17, 3.8f, 13.2f, 13.5f, 3.5f, 16.5f, 6.5f, 6.8f, 16.2f, 3, 17], [11.5f, 5.5f, 14.5f, 8.5f]),
        IconKind.Check => Lines([4, 10.5f, 8.2f, 14.7f, 16, 5.8f]),
        IconKind.Warning => Lines([10, 3, 18, 16.5f, 2, 16.5f, 10, 3], [10, 8, 10, 11.8f], [10, 14, 10, 14.1f]),
        IconKind.Problem => With(Lines([7.3f, 7.3f, 12.7f, 12.7f], [12.7f, 7.3f, 7.3f, 12.7f]), Circle(10, 10, 7.5f)),
        IconKind.Close => Lines([5, 5, 15, 15], [15, 5, 5, 15]),
        IconKind.Down => Lines([5.5f, 8, 10, 12.5f, 14.5f, 8]),
        IconKind.Right => Lines([8, 5.5f, 12.5f, 10, 8, 14.5f]),
        IconKind.Folder => Lines([2.5f, 16, 2.5f, 4.5f, 8, 4.5f, 9.8f, 6.8f, 17.5f, 6.8f, 17.5f, 16, 2.5f, 16]),
        IconKind.Save =>
            Lines([3, 3, 14, 3, 17, 6, 17, 17, 3, 17, 3, 3], [6.5f, 17, 6.5f, 11.5f, 13.5f, 11.5f, 13.5f, 17],
            [7, 3, 7, 6.5f, 12, 6.5f, 12, 3]),
        IconKind.Import => Lines([10, 3, 10, 12], [6, 8.5f, 10, 12.5f, 14, 8.5f], [3, 13, 3, 17, 17, 17, 17, 13]),
        IconKind.Export => Lines([10, 12.5f, 10, 3.5f], [6, 7, 10, 3, 14, 7], [3, 13, 3, 17, 17, 17, 17, 13]),
        IconKind.Photo => With(Lines([2.5f, 4, 17.5f, 4, 17.5f, 16, 2.5f, 16, 2.5f, 4],
            [2.5f, 14, 7.5f, 9.5f, 11.5f, 13, 13.5f, 11.2f, 17.5f, 14.5f]), Circle(13.3f, 7.6f, 1.2f)),
        IconKind.Undo => Undo(),
        IconKind.Calendar => Lines([3, 4.5f, 17, 4.5f, 17, 17, 3, 17, 3, 4.5f], [3, 8.5f, 17, 8.5f], [7, 2.5f, 7, 6],
            [13, 2.5f, 13, 6]),
        _ => Lines([3, 7, 3, 3, 7, 3], [13, 3, 17, 3, 17, 7], [17, 13, 17, 17, 13, 17], [7, 17, 3, 17, 3, 13]),
    };

    private static GraphicsPath Undo()
    {
        var path = Lines([7, 3.5f, 3.5f, 7, 7, 10.5f], [3.5f, 7, 11.5f, 7]);
        path.StartFigure();
        path.AddArc(7, 7, 9.5f, 9, 270, 180);
        path.AddLine(11.5f, 16, 7, 16);
        return path;
    }

    /// <summary>Each array is one line: x, y, x, y. A line that ends where it starts is closed.</summary>
    private static GraphicsPath Lines(params float[][] lines)
    {
        var path = new GraphicsPath();
        foreach (var line in lines)
        {
            var points = new PointF[line.Length / 2];
            for (var i = 0; i < points.Length; i++)
                points[i] = new PointF(line[i * 2], line[i * 2 + 1]);
            path.StartFigure();
            path.AddLines(points);
            if (points.Length > 3 && points[0] == points[^1])
                path.CloseFigure();
        }
        return path;
    }

    private static RectangleF Circle(float x, float y, float radius) =>
        new(x - radius, y - radius, radius * 2, radius * 2);

    private static GraphicsPath With(GraphicsPath path, RectangleF circle)
    {
        path.StartFigure();
        path.AddEllipse(circle);
        return path;
    }
}
