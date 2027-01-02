namespace VietnamNest.Shop.Mockups;

/// <summary>A picture in memory: rows from the top, four bytes a pixel in the order blue, green, red, alpha.</summary>
public sealed class PixelImage
{
    public const int BytesPerPixel = 4;

    public PixelImage(int width, int height, byte[]? pixels = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        (Width, Height) = (width, height);
        Pixels = pixels ?? new byte[checked(width * height * BytesPerPixel)];
        if (Pixels.Length != width * height * BytesPerPixel)
            throw new ArgumentException("The bytes do not fit the size.", nameof(pixels));
    }

    public int Width { get; }
    public int Height { get; }
    public byte[] Pixels { get; }
    public int Stride => Width * BytesPerPixel;

    public PixelImage Copy() => new(Width, Height, (byte[])Pixels.Clone());

    internal int At(int x, int y) => (y * Width + x) * BytesPerPixel;

    /// <summary>
    /// The picture with its longer side at most this many pixels, each the average of what it stands for.
    /// Returns itself when it is small enough.
    /// </summary>
    public PixelImage Shrink(int longestSide)
    {
        var factor = longestSide / (double)Math.Max(Width, Height);
        if (factor >= 1)
            return this;
        var small = new PixelImage(Math.Max(1, (int)Math.Round(Width * factor)),
            Math.Max(1, (int)Math.Round(Height * factor)));
        var columns = Shares(Width, small.Width);
        var rows = Shares(Height, small.Height);
        Parallel.For(0, small.Height, () => new float[small.Width * BytesPerPixel], (y, _, sums) =>
        {
            Array.Clear(sums);
            foreach (var (row, share) in rows[y])
                AddRow(row, share, columns, sums);
            var at = small.At(0, y);
            for (var i = 0; i < sums.Length; i++)
                small.Pixels[at + i] = (byte)Math.Min(255, sums[i] + 0.5f);
            return sums;
        }, _ => { });
        return small;
    }

    private void AddRow(int row, float share, (int At, float Share)[][] columns, float[] sums)
    {
        var start = At(0, row);
        for (var x = 0; x < columns.Length; x++)
        {
            float blue = 0, green = 0, red = 0, alpha = 0;
            foreach (var (column, part) in columns[x])
            {
                var i = start + column * BytesPerPixel;
                blue += Pixels[i] * part;
                green += Pixels[i + 1] * part;
                red += Pixels[i + 2] * part;
                alpha += Pixels[i + 3] * part;
            }
            var to = x * BytesPerPixel;
            sums[to] += blue * share;
            sums[to + 1] += green * share;
            sums[to + 2] += red * share;
            sums[to + 3] += alpha * share;
        }
    }

    /// <summary>Which old pixels make each new one, and how much of each.</summary>
    private static (int At, float Share)[][] Shares(int from, int to)
    {
        var step = from / (double)to;
        return Enumerable.Range(0, to).Select(i =>
        {
            var (start, end) = (i * step, (i + 1) * step);
            var first = (int)start;
            var last = Math.Min(from - 1, (int)Math.Ceiling(end) - 1);
            return Enumerable.Range(first, last - first + 1).Select(at =>
                (at, (float)((Math.Min(end, at + 1) - Math.Max(start, at)) / step))).ToArray();
        }).ToArray();
    }
}
