namespace VietnamNest.Shop.Workflows;

/// <summary>
/// Tells from a part's code which sign of the order it belongs to: "B3-1-M" is the second sign. Codes are
/// saved with the order, so an old order is priced again without its drawings being matched up.
/// </summary>
internal static class SignCodes
{
    /// <summary>In front of the code of every customer drawing.</summary>
    public const string Laser = "CAT-";

    private const int Alphabet = 26;

    /// <summary>"A" for the first sign. Empty when it is the only one.</summary>
    public static string PrefixOf(int sign, int signCount) => signCount == 1 ? "" : LettersOf(sign);

    public static bool IsLaser(string code) => code.StartsWith(Laser, StringComparison.Ordinal);

    /// <summary>The sign's place in the order.</summary>
    public static int SignOf(string code, int signCount)
    {
        if (signCount == 1)
            return 0;
        var sign = 0;
        foreach (var letter in code.TakeWhile(char.IsAsciiLetterUpper))
            sign = sign * Alphabet + letter - 'A' + 1;
        return sign - 1;
    }

    private static string LettersOf(int sign) =>
        (sign < Alphabet ? "" : LettersOf(sign / Alphabet - 1)) + (char)('A' + sign % Alphabet);
}
