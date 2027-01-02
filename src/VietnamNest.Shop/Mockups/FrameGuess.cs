using System.Numerics;

namespace VietnamNest.Shop.Mockups;

/// <summary>
/// A first frame for a new photo: a place where signs usually hang, tilted the way the ledges, doors and
/// walls around it run. The shop then only nudges the corners.
/// </summary>
public static class FrameGuess
{
    private const int LongSide = 700;
    private const int Bins = 121;
    private const double WidestTilt = 30 * Math.PI / 180;

    // Slanted lines must be this much stronger than chance before they count.
    private const double ClearPeak = 3;

    public static WallFrame For(PixelImage photo)
    {
        var small = photo.Shrink(LongSide);
        var (width, height) = (photo.Width, photo.Height);
        var gray = new Gray(small);
        var (left, right) = (0.22, 0.78);
        // Shop signs hang above the door: a little over the middle of most photos.
        var (top, bottom) = (0.26, 0.46);
        var high = Math.Tan(gray.Tilt(0.15, 0.10, 0.85, 0.38, isLevel: true));
        var low = Math.Tan(gray.Tilt(0.15, 0.40, 0.85, 0.75, isLevel: true));
        // Those were read at a quarter and a little over half of the height.
        var (upper, lower) = (double.Lerp(high, low, 0.06), double.Lerp(high, low, 0.66));
        var near = Math.Tan(gray.Tilt(0.05, 0.15, 0.42, 0.85, isLevel: false));
        var far = Math.Tan(gray.Tilt(0.58, 0.15, 0.95, 0.85, isLevel: false));
        var half = (right - left) * width / 2;
        var rise = (bottom - top) * height / 2;
        return new WallFrame(Corner(left, top, -half * upper, -rise * near),
            Corner(right, top, half * upper, -rise * far), Corner(right, bottom, half * lower, rise * far),
            Corner(left, bottom, -half * lower, rise * near));

        PixelPoint Corner(double x, double y, double down, double across) =>
            new(Math.Round(x * width + across, 1), Math.Round(y * height + down, 1));
    }

    /// <summary>A ruler across the lower part of the frame, for the shop to lay along a door.</summary>
    public static KnownLength RulerFor(WallFrame frame)
    {
        var square = Homography.FromUnitSquare(frame.BottomLeft, frame.BottomRight, frame.TopRight, frame.TopLeft);
        return new KnownLength(Rounded(square.Map(0.2, -0.35)), Rounded(square.Map(0.8, -0.35)));

        static PixelPoint Rounded(PixelPoint p) => new(Math.Round(p.X, 1), Math.Round(p.Y, 1));
    }

    private sealed class Gray(PixelImage image)
    {
        private readonly float[] values = Enumerable.Range(0, image.Width * image.Height).Select(i =>
            Tones.Brightness(new Vector3(image.Pixels[i * 4 + 2], image.Pixels[i * 4 + 1], image.Pixels[i * 4])))
            .ToArray();

        /// <summary>
        /// The angle most edges in a part of the picture have, from level or from upright; zero when none
        /// stands out.
        /// </summary>
        public double Tilt(double left, double top, double right, double bottom, bool isLevel)
        {
            var strengths = new double[Bins];
            var (firstRow, lastRow) = Range(top, bottom, image.Height);
            var (firstColumn, lastColumn) = Range(left, right, image.Width);
            for (var y = firstRow; y <= lastRow; y++)
            {
                for (var x = firstColumn; x <= lastColumn; x++)
                    Count(x, y, isLevel, strengths);
            }
            return PeakOf(strengths);

            // An edge is told from the pixels around it, so the outermost ones are left out.
            static (int First, int Last) Range(double low, double high, int size) =>
                (Math.Max(1, (int)(low * size)), Math.Min(size - 2, (int)(high * size)));
        }

        private void Count(int x, int y, bool isLevel, double[] strengths)
        {
            var i = y * image.Width + x;
            var across = values[i - image.Width + 1] + 2 * values[i + 1] + values[i + image.Width + 1]
                - values[i - image.Width - 1] - 2 * values[i - 1] - values[i + image.Width - 1];
            var down = values[i + image.Width - 1] + 2 * values[i + image.Width] + values[i + image.Width + 1]
                - values[i - image.Width - 1] - 2 * values[i - image.Width] - values[i - image.Width + 1];
            // An edge runs square to the way the brightness changes.
            var angle = isLevel ? Math.Atan2(-across * Math.Sign(down), Math.Abs(down))
                : Math.Atan2(-down * Math.Sign(across), Math.Abs(across));
            if (Math.Abs(angle) >= WidestTilt)
                return;
            strengths[(int)Math.Round((angle / WidestTilt + 1) * (Bins - 1) / 2)] +=
                Math.Sqrt(across * across + down * down);
        }

        private static double PeakOf(double[] strengths)
        {
            var calm = strengths.Select((_, i) => strengths.Skip(Math.Max(0, i - 2)).Take(5).Average()).ToList();
            var best = calm.IndexOf(calm.Max());
            var usual = calm.Order().ElementAt(calm.Count / 2);
            if (calm[best] < ClearPeak * usual || best < 3 || best > Bins - 4)
                return 0;
            var (weight, sum) = (0.0, 0.0);
            for (var i = best - 3; i <= best + 3; i++)
                (weight, sum) = (weight + strengths[i], sum + strengths[i] * i);
            return (sum / weight * 2 / (Bins - 1) - 1) * WidestTilt;
        }
    }
}
