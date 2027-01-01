using System.Text;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Pricing;

/// <summary>Letters as customers count them: "Ế" is one, a space, a full stop or a loose mark is none.</summary>
public static class SignLetters
{
    public static IReadOnlyList<SignGlyph> Of(SignArtwork artwork) =>
        artwork.Glyphs.Where(glyph => IsLetter(glyph.Text)).ToList();

    public static int Count(SignArtwork artwork) => Of(artwork).Count;

    private static bool IsLetter(string text) => text.Normalize(NormalizationForm.FormC).Any(character =>
        char.IsLetterOrDigit(character) || char.IsSymbol(character) || char.IsSurrogate(character)
        || "&@#%*".Contains(character));
}
