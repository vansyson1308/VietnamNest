using System.Numerics;

namespace VietnamNest.Shop.Mockups;

/// <summary>Paints plain wall over an old sign, in the colors found just outside the frame.</summary>
internal static class OldSignEraser
{
    private const int Steps = 48;
    private const double FirstAway = 0.012;
    private const double LastAway = 0.05;
    private const double Feather = 0.012;

    public static PixelImage Erase(PixelImage photo, WallFrame frame)
    {
        var square = Homography.FromUnitSquare(frame.BottomLeft, frame.BottomRight, frame.TopRight, frame.TopLeft);
        var edges = new Edges(photo, square);
        var clean = photo.Copy();
        var toSquare = square.Inverse();
        var corners = frame.Corners();
        var (left, right) = (Inside(corners.Min(p => p.X) - 4, photo.Width),
            Inside(corners.Max(p => p.X) + 4, photo.Width));
        var (top, bottom) = (Inside(corners.Min(p => p.Y) - 4, photo.Height),
            Inside(corners.Max(p => p.Y) + 4, photo.Height));
        Parallel.For(top, bottom, y =>
        {
            for (var x = left; x < right; x++)
            {
                var at = toSquare.Map(x + 0.5, y + 0.5);
                var inside = Math.Min(Math.Min(at.X, 1 - at.X), Math.Min(at.Y, 1 - at.Y));
                var share = (float)Math.Clamp(inside / Feather + 1, 0, 1);
                if (share > 0)
                    Paint(clean, x, y, edges.At(at), share, edges.Grain);
            }
        });
        return clean;
    }

    private static int Inside(double value, int size) => (int)Math.Clamp(Math.Round(value), 0, size);

    private static void Paint(PixelImage photo, int x, int y, Vector3 color, float share, float grain)
    {
        var i = photo.At(x, y);
        var speck = (Noise.At(x, y) + Noise.At(x / 3, y / 3 + 7919) - 1) * grain;
        var old = new Vector3(photo.Pixels[i], photo.Pixels[i + 1], photo.Pixels[i + 2]);
        var mixed = Vector3.Clamp(Vector3.Lerp(old, color + new Vector3(speck), share), Vector3.Zero, new Vector3(255));
        (photo.Pixels[i], photo.Pixels[i + 1], photo.Pixels[i + 2]) =
            ((byte)(mixed.X + 0.5f), (byte)(mixed.Y + 0.5f), (byte)(mixed.Z + 0.5f));
    }

    /// <summary>The wall's color along the four sides, and every color between them.</summary>
    private sealed class Edges
    {
        private readonly Vector3[] below;
        private readonly Vector3[] above;
        private readonly Vector3[] left;
        private readonly Vector3[] right;

        public Edges(PixelImage photo, Homography square)
        {
            var roughness = new List<float>();
            below = Side((along, away) => square.Map(along, -away));
            above = Side((along, away) => square.Map(along, 1 + away));
            left = Side((along, away) => square.Map(-away, along));
            right = Side((along, away) => square.Map(1 + away, along));
            Grain = Math.Clamp(roughness.Order().ElementAt(roughness.Count / 2), 0.5f, 5);

            Vector3[] Side(Func<double, double, PixelPoint> place)
            {
                var colors = Enumerable.Range(0, Steps + 1)
                    .Select(i => Typical(photo, place, i / (double)Steps, roughness)).ToArray();
                return Calm(colors);
            }
        }

        /// <summary>How rough the wall is, in steps of a byte.</summary>
        public float Grain { get; }

        /// <summary>Each side's color carried across, less what the corners count twice.</summary>
        public Vector3 At(PixelPoint at)
        {
            var (x, y) = ((float)Math.Clamp(at.X, 0, 1), (float)Math.Clamp(at.Y, 0, 1));
            var upright = Vector3.Lerp(On(below, x), On(above, x), y);
            var level = Vector3.Lerp(On(left, y), On(right, y), x);
            var corners = Vector3.Lerp(Vector3.Lerp(Corner(below[0], left[0]), Corner(below[^1], right[0]), x),
                Vector3.Lerp(Corner(above[0], left[^1]), Corner(above[^1], right[^1]), x), y);
            return upright + level - corners;
        }

        private static Vector3 Corner(Vector3 a, Vector3 b) => (a + b) / 2;

        private static Vector3 On(Vector3[] side, float along)
        {
            var at = along * Steps;
            var i = Math.Min(Steps - 1, (int)at);
            return Vector3.Lerp(side[i], side[i + 1], at - i);
        }

        /// <summary>The middle one of the colors outward from a place, which passes over a cable or a joint.</summary>
        private static Vector3 Typical(PixelImage photo, Func<double, double, PixelPoint> place, double along,
            List<float> roughness)
        {
            var found = new List<Vector3>();
            for (var i = 0; i < 9; i++)
            {
                var p = place(along, FirstAway + (LastAway - FirstAway) * i / 8);
                var at = photo.At((int)Math.Clamp(p.X, 0, photo.Width - 1), (int)Math.Clamp(p.Y, 0, photo.Height - 1));
                found.Add(new Vector3(photo.Pixels[at], photo.Pixels[at + 1], photo.Pixels[at + 2]));
            }
            found.Sort((a, b) => (a.X + a.Y + a.Z).CompareTo(b.X + b.Y + b.Z));
            roughness.Add(Vector3.Distance(found[2], found[6]) / 3);
            return (found[3] + found[4] + found[5]) / 3;
        }

        private static Vector3[] Calm(Vector3[] colors)
        {
            const int reach = 6;
            return colors.Select((_, i) =>
            {
                var around = colors.Skip(i - reach).Take(Math.Min(reach, i) + reach + 1).ToList();
                return around.Aggregate(Vector3.Zero, (sum, color) => sum + color) / around.Count;
            }).ToArray();
        }
    }
}
