using OpenNest.Localization;

namespace OpenNest.Translated
{
    /// <summary>
    /// How windows show the lengths kept on a PC in inches whatever a nest's units are: in
    /// millimeters in Vietnamese.
    /// </summary>
    internal static class PcLength
    {
        internal static bool InMillimeters => Tr.Language == "vi";

        internal static string Suffix => InMillimeters ? "mm" : "in";

        private static decimal PerInch => InMillimeters ? 25.4m : 1m;

        internal static decimal Shown(double inches) => (decimal)inches * PerInch;

        internal static double Inches(decimal shown) => (double)(shown / PerInch);
    }
}
