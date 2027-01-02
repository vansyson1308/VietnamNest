using System.Globalization;
using System.Text;

namespace VietnamNest.Shop.Pricing;

/// <summary>
/// Sheets the price list keeps as one line though they are bought in many colors. A red and a blue one cost
/// the same but never share a cut, so parts, sheets and leftovers carry the color.
/// </summary>
public static class SheetColors
{
    /// <summary>What the price list calls the color of a sheet that is bought in any color.</summary>
    public const string Any = "màu";

    public static bool IsAny(SheetMaterial? material) => material is { Color: Any };

    /// <summary>The color as parts carry it: "Đỏ " and "đỏ" are one color.</summary>
    public static string Key(string color) =>
        color.Trim().Normalize(NormalizationForm.FormC).ToLower(CultureInfo.InvariantCulture);

    /// <summary>"Mica đỏ 2 mm" for "Mica màu 2 mm" in red.</summary>
    public static string NameOf(SheetMaterial material, string color) => NameOf(material.Name, color);

    public static string NameOf(string name, string color)
    {
        const string anyColor = $" {Any} ";
        if (color.Length == 0)
            return name;
        return name.Contains(anyColor, StringComparison.Ordinal)
            ? name.Replace(anyColor, $" {color} ", StringComparison.Ordinal)
            : $"{name}, {color}";
    }
}
