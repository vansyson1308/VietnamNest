namespace VietnamNest.Shop.Leds;

/// <summary>Numbered points sorted into squares, to find those around a spot without looking at all of them.</summary>
internal sealed class NearbyGrid(double cell)
{
    private readonly Dictionary<(int, int), List<int>> squares = [];

    public void Add(int number, double x, double y)
    {
        var square = (SquareOf(x), SquareOf(y));
        if (!squares.TryGetValue(square, out var inside))
            squares[square] = inside = [];
        inside.Add(number);
    }

    public void Clear() => squares.Clear();

    /// <summary>Every point within a distance, and some a little further away.</summary>
    public IEnumerable<int> Around(double x, double y, double distance)
    {
        var (left, right) = (SquareOf(x - distance), SquareOf(x + distance));
        var (bottom, top) = (SquareOf(y - distance), SquareOf(y + distance));
        for (var column = left; column <= right; column++)
        {
            for (var row = bottom; row <= top; row++)
            {
                if (!squares.TryGetValue((column, row), out var inside))
                    continue;
                foreach (var number in inside)
                    yield return number;
            }
        }
    }

    private int SquareOf(double at) => (int)Math.Floor(at / cell);
}
