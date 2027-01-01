using System.Globalization;
using System.Text;

namespace VietnamNest.Shop.Importing;

/// <summary>Compares names typed with or without Vietnamese marks.</summary>
internal static class VietnameseText
{
    /// <summary>Lower case without marks: "Mặt Bích" and "mat bich" become the same.</summary>
    public static string Plain(string text)
    {
        var plain = new StringBuilder(text.Length);
        foreach (var letter in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)
                plain.Append(letter is 'đ' or 'Đ' ? 'd' : char.ToLowerInvariant(letter));
        }
        return plain.ToString();
    }
}
