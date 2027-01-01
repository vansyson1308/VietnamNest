namespace VietnamNest.Shop.Signs;

/// <summary>How deep the sides of raised letters usually are.</summary>
public static class ReturnDepths
{
    // Letter height and depth in millimeters. Small letters are deeper than a tenth of their height,
    // because the LEDs need the room; very large ones are shallower, because of weight and wind.
    private static readonly (double Height, double Depth)[] Usual =
    [
        (200, 30), (250, 40), (350, 50), (400, 50), (500, 60), (600, 60), (1200, 120), (4000, 320), (6000, 450),
    ];

    private const double CutStep = 10;

    /// <summary>The box behind a cut-out panel, deep enough to hide the dots of the LEDs.</summary>
    public const double PanelBoxMm = 80;

    /// <summary>
    /// The usual depth for a letter height, rounded to the nearest height sold, or to 10 mm when the
    /// strips are cut from sheet.
    /// </summary>
    public static double For(double letterHeightMm, IReadOnlyList<double> heightsSold)
    {
        var depth = Interpolate(letterHeightMm);
        return heightsSold.Count == 0
            ? Math.Round(depth / CutStep, MidpointRounding.AwayFromZero) * CutStep
            : heightsSold.OrderBy(height => Math.Abs(height - depth)).ThenByDescending(height => height).First();
    }

    private static double Interpolate(double height)
    {
        if (height <= Usual[0].Height)
            return Usual[0].Depth;
        for (var i = 1; i < Usual.Length; i++)
        {
            var (from, to) = (Usual[i - 1], Usual[i]);
            if (height <= to.Height)
                return from.Depth + (to.Depth - from.Depth) * (height - from.Height) / (to.Height - from.Height);
        }
        return Usual[^1].Depth;
    }
}
