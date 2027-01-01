using System.Text.RegularExpressions;
using VietnamNest.Shop.Cutting;

namespace VietnamNest.Shop.Importing;

/// <summary>Judges from a layer's name what its lines are for, in the words shops and CAD programs use.</summary>
internal static class LayerUses
{
    private static readonly TimeSpan RegexTime = TimeSpan.FromSeconds(1);

    private static readonly Regex Engrave = new(
        @"(?<![a-z])(?:khac|engrave|engraving|etch|scribe|mark|marking|vach dau|lay dau)(?![a-z])",
        RegexOptions.CultureInvariant, RegexTime);

    private static readonly Regex Guide = new(
        @"(?<![a-z])(?:chan|duong chan|gap|bend|bends|fold|dim|dims|dimension|kich thuoc|ghi chu|note|notes|khung|"
        + "khung ten|title|border|center|centre|tam|truc|duong tam|hidden|net dut|net khuat|plate|rapid|huong dan)"
        + "(?![a-z])",
        RegexOptions.CultureInvariant, RegexTime);

    public static PathUse Of(string layer, bool isDashed)
    {
        var name = VietnameseText.Plain(layer).Replace('_', ' ').Replace('-', ' ');
        if (Engrave.IsMatch(name))
            return PathUse.Engrave;
        return isDashed || Guide.IsMatch(name) ? PathUse.Guide : PathUse.Cut;
    }
}
