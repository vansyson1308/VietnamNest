using System.Globalization;
using System.Text;

namespace VietnamNest.Shop.Fonts;

/// <summary>The 134 accented Vietnamese letters, and how the two old one-byte systems write them.</summary>
public static class VietnameseLetters
{
    public const string Lower =
        "áàảãạăắằẳẵặâấầẩẫậđéèẻẽẹêếềểễệíìỉĩịóòỏõọôốồổỗộơớờởỡợúùủũụưứừửữựýỳỷỹỵ";

    public const string Upper =
        "ÁÀẢÃẠĂẮẰẲẴẶÂẤẦẨẪẬĐÉÈẺẼẸÊẾỀỂỄỆÍÌỈĨỊÓÒỎÕỌÔỐỒỔỖỘƠỚỜỞỠỢÚÙỦŨỤƯỨỪỬỮỰÝỲỶỸỴ";

    public const string All = Lower + Upper;

    // In the order of Lower. VNI gives most letters a second character for the accent; the capitals
    // use the capital forms of the same characters.
    private const string VniLower =
        "aù aø aû aõ aï aê aé aè aú aü aë aâ aá aà aå aã aä ñ eù eø eû eõ eï eâ eá eà eå eã eä í ì æ ó ò " +
        "où oø oû oõ oï oâ oá oà oå oã oä ô ôù ôø ôû ôõ ôï uù uø uû uõ uï ö öù öø öû öõ öï yù yø yû yõ î";

    private const string Tcvn3Lower =
        "¸µ¶·¹¨¾»¼½Æ©ÊÇÈÉË®ÐÌÎÏÑªÕÒÓÔÖÝ×ØÜÞãßáâä«èåæçé¬íêëìîóïñòô\u00ADøõö÷ùýúûüþ";

    // TCVN3 has its own bytes only for the capitals without a tone.
    private const string Tcvn3UpperLetters = "ĂÂÊÔƠƯĐ";
    private const string Tcvn3UpperBytes = "¡¢£¤¥¦§";

    private static readonly Dictionary<char, string> Vni = BuildVni();
    private static readonly Dictionary<char, char> Tcvn3 = BuildTcvn3();

    public static bool Contains(char letter) => Vni.ContainsKey(letter);

    /// <summary>The characters a VNI font draws the letter with, or null when it is not an accented letter.</summary>
    public static string? ToVni(char letter) => Vni.GetValueOrDefault(letter);

    /// <summary>
    /// The character a TCVN3 font draws the letter with. Null for anything else, and for a capital with a
    /// tone: that is the small letter in the font's "…H" companion.
    /// </summary>
    public static char? ToTcvn3(char letter) => Tcvn3.TryGetValue(letter, out var code) ? code : null;

    public static bool IsCombiningMark(Rune rune) =>
        Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark;

    private static Dictionary<char, string> BuildVni()
    {
        var codes = VniLower.Split(' ');
        var result = new Dictionary<char, string>();
        for (var i = 0; i < Lower.Length; i++)
        {
            result[Lower[i]] = codes[i];
            result[Upper[i]] = codes[i].ToUpperInvariant();
        }
        return result;
    }

    private static Dictionary<char, char> BuildTcvn3()
    {
        var result = new Dictionary<char, char>();
        for (var i = 0; i < Lower.Length; i++)
            result[Lower[i]] = Tcvn3Lower[i];
        for (var i = 0; i < Tcvn3UpperLetters.Length; i++)
            result[Tcvn3UpperLetters[i]] = Tcvn3UpperBytes[i];
        return result;
    }
}
