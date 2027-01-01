using System.Globalization;
using System.Text;

namespace VietnamNest.Shop.Cutting.Export;

/// <summary>Short file names in plain capitals and digits, which every controller reads.</summary>
internal static class FileNames
{
    private const int CodeLength = 4;
    private const string DefaultCode = "VN";

    /// <summary>"Đơn 12" becomes "DON1".</summary>
    public static string Clean(string code)
    {
        var plain = new StringBuilder();
        foreach (var letter in code.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD))
        {
            if (char.IsAsciiLetterOrDigit(letter))
                plain.Append(char.ToUpperInvariant(letter));
        }
        return plain.Length == 0 ? DefaultCode : plain.ToString(0, Math.Min(CodeLength, plain.Length));
    }

    public static string Numbered(string code, char kind, int number) =>
        Clean(code) + kind + number.ToString("00", CultureInfo.InvariantCulture);
}
