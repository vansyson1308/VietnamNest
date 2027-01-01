using System.Globalization;

namespace VietnamNest.Shop.Pricing;

/// <summary>Writes amounts of dong the way Vietnamese quotes show them, whatever the computer's language.</summary>
public static class VietnameseMoney
{
    private const ulong Billion = 1_000_000_000;

    private static readonly NumberFormatInfo Dots = new()
    {
        NumberGroupSeparator = ".",
        NumberDecimalSeparator = ",",
        NegativeSign = "-",
    };

    private static readonly string[] Digits =
        ["không", "một", "hai", "ba", "bốn", "năm", "sáu", "bảy", "tám", "chín"];

    /// <summary>"1.234.567 đ".</summary>
    public static string Format(long vnd) => vnd.ToString("#,##0", Dots) + " đ";

    /// <summary>"Một triệu hai trăm nghìn đồng chẵn": the line under a quote's total.</summary>
    public static string InWords(long vnd)
    {
        if (vnd == 0)
            return "Không đồng";
        // Negating long.MinValue would overflow, so step one closer to zero first.
        var magnitude = vnd < 0 ? (ulong)-(vnd + 1) + 1 : (ulong)vnd;
        var words = (vnd < 0 ? "âm " : "") + Read(magnitude) + (magnitude % 1000 == 0 ? " đồng chẵn" : " đồng");
        return char.ToUpperInvariant(words[0]) + words[1..];
    }

    private static string Read(ulong number)
    {
        if (number < Billion)
            return ReadBelowBillion(number, false);
        var billions = Read(number / Billion) + " tỷ";
        var rest = number % Billion;
        return rest == 0 ? billions : billions + " " + ReadBelowBillion(rest, true);
    }

    private static string ReadBelowBillion(ulong number, bool follows)
    {
        var words = new List<string>();
        AddGroup(number / 1_000_000, " triệu");
        AddGroup(number / 1000 % 1000, " nghìn");
        AddGroup(number % 1000, "");
        return string.Join(" ", words);

        void AddGroup(ulong group, string unit)
        {
            if (group > 0)
                words.Add(ReadGroup((int)group, follows || words.Count > 0) + unit);
        }
    }

    /// <summary>Three digits; a group after another names its empty hundreds: "không trăm lẻ năm".</summary>
    private static string ReadGroup(int group, bool follows)
    {
        var (hundreds, tens, ones) = (group / 100, group / 10 % 10, group % 10);
        var namesHundreds = hundreds > 0 || follows;
        var words = new List<string>();
        if (namesHundreds)
            words.Add(Digits[hundreds] + " trăm");
        if (tens == 0 && ones > 0)
            words.Add((namesHundreds ? "lẻ " : "") + Digits[ones]);
        else if (tens == 1)
            words.Add("mười" + (ones == 0 ? "" : " " + (ones == 5 ? "lăm" : Digits[ones])));
        else if (tens > 1)
            words.Add(Digits[tens] + " mươi" + OnesAfterTens(ones));
        return string.Join(" ", words);
    }

    private static string OnesAfterTens(int ones) => ones switch
    {
        0 => "",
        1 => " mốt",
        4 => " tư",
        5 => " lăm",
        _ => " " + Digits[ones],
    };
}
