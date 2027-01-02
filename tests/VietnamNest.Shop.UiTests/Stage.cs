using System.Drawing.Imaging;
using OpenNest.Product;

namespace VietnamNest.Shop.UiTests;

/// <summary>
/// A window of any size to put a control in, also one larger than the screen of the computer the tests
/// run on, and to take its picture.
/// </summary>
internal sealed class Stage : IDisposable
{
    /// <summary>What is left of a 1366 by 768 screen beside the task bar and the window's title.</summary>
    public static readonly Size SmallScreen = new(1366, 697);

    public static readonly Size LargeScreen = new(1920, 1009);

    private readonly Form window = new()
    {
        FormBorderStyle = FormBorderStyle.None,
        StartPosition = FormStartPosition.Manual,
        ShowInTaskbar = false,
        Location = Point.Empty,
        Size = new Size(600, 400),
        AutoScaleMode = AutoScaleMode.None,
        BackColor = Theme.Page,
    };

    public Stage(Control content, Size size)
    {
        Content = content;
        content.Dock = DockStyle.None;
        content.Bounds = new Rectangle(Point.Empty, size);
        window.Controls.Add(content);
        BusyWatch.Follow(content);
        window.Show();
        WindowThread.Settle();
    }

    public Control Content { get; }

    public void Resize(Size size)
    {
        Content.Size = size;
        WindowThread.Settle();
    }

    /// <summary>Saves a picture when SHOP_SHOTS names a folder; always paints, so paint errors show.</summary>
    public void Shoot(string name) => Shoot(Content, name);

    public static void Shoot(Control control, string name)
    {
        WindowThread.Settle();
        using var picture = new Bitmap(control.Width, control.Height);
        control.DrawToBitmap(picture, new Rectangle(Point.Empty, control.Size));
        if (Environment.GetEnvironmentVariable("SHOP_SHOTS") is not { Length: > 0 } folder)
            return;
        Directory.CreateDirectory(folder);
        picture.Save(Path.Combine(folder, $"{name}.png"), ImageFormat.Png);
    }

    public void Dispose() => window.Dispose();
}
