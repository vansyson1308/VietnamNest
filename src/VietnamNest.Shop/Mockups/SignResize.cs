using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Mockups;

/// <summary>Changes the size in the order to the one the sign was given on the photo.</summary>
public static class SignResize
{
    private const double SmallestLetterMm = 10;
    private const double LargestLetterMm = 10_000;

    /// <summary>
    /// The whole sign larger or smaller, letters to a full millimeter. The depth of the sides and the sheets
    /// stay as chosen.
    /// </summary>
    public static SignSpec By(SignSpec spec, double factor)
    {
        if (!double.IsFinite(factor) || factor <= 0)
            throw new ArgumentOutOfRangeException(nameof(factor));
        return spec with
        {
            Lines = spec.Lines.Select(line => line with
            {
                CapHeightMm = Letter(line.CapHeightMm * factor),
                LetterSpacingMm = Math.Round(line.LetterSpacingMm * factor, 1),
                GapBelowMm = Math.Round(line.GapBelowMm * factor),
            }).ToList(),
            Artwork = spec.Artwork is { } artwork
                ? artwork with { HeightMm = Letter(artwork.HeightMm * factor) } : null,
            Panel = spec.Panel is { } panel
                ? panel with
                {
                    WidthMm = Math.Round(panel.WidthMm * factor),
                    HeightMm = Math.Round(panel.HeightMm * factor),
                }
                : null,
        };
    }

    private static double Letter(double mm) => Math.Clamp(Math.Round(mm), SmallestLetterMm, LargestLetterMm);
}
