using System;
using System.Globalization;

namespace OpenNest.Forms
{
    /// <summary>Shape Library lengths in a nest in millimeters, where the shapes' own sizes are in inches.</summary>
    internal static class ShapeLength
    {
        internal const double MillimetersPerInch = 25.4;

        /// <summary>A standard size, such as a flange's, exactly.</summary>
        internal static double ToMillimeters(double inches) => System.Math.Round(inches * MillimetersPerInch, 4);

        /// <summary>A size to start from: a 12 x 6 inch rectangle starts as 300 x 150, not 304.8 x 152.4.</summary>
        internal static double RoundMillimeters(double inches)
        {
            var length = inches * MillimetersPerInch;
            var step = length >= 50 ? 10 : length >= 5 ? 1 : 0.5;
            return System.Math.Round(length / step) * step;
        }

        internal static string Format(double length) => length.ToString("0.###", CultureInfo.CurrentCulture);

        /// <summary>Reads "120 mm", or a length in inches or feet such as 3/8" converted.</summary>
        internal static double Parse(string text)
        {
            var typed = (text ?? "").Trim();
            if (typed.EndsWith("mm", StringComparison.OrdinalIgnoreCase)
                && double.TryParse(typed[..^2], NumberStyles.Float, CultureInfo.CurrentCulture, out var length))
                return length;
            return ArchUnits.ParseToInches(typed) * MillimetersPerInch;
        }
    }
}
