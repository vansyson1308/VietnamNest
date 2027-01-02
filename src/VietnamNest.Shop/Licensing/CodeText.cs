using System.Text;

namespace VietnamNest.Shop.Licensing;

/// <summary>
/// Bytes as capitals and digits that survive being read over the phone or pasted through a chat:
/// no I, L, O or U, and a typed O or I still reads as 0 or 1 (Crockford's base 32).
/// </summary>
internal static class CodeText
{
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const int BitsPerLetter = 5;

    public static string Write(ReadOnlySpan<byte> bytes, int groupLength)
    {
        var text = new StringBuilder();
        var (pending, pendingBits, letters) = (0, 0, 0);
        foreach (var value in bytes)
        {
            pending = (pending << 8) | value;
            pendingBits += 8;
            while (pendingBits >= BitsPerLetter)
            {
                pendingBits -= BitsPerLetter;
                Add(pending >> pendingBits);
            }
            pending &= (1 << pendingBits) - 1;
        }
        if (pendingBits > 0)
            Add(pending << (BitsPerLetter - pendingBits));
        return text.ToString();

        void Add(int letter)
        {
            if (letters > 0 && letters % groupLength == 0)
                text.Append('-');
            text.Append(Alphabet[letter & 31]);
            letters++;
        }
    }

    /// <summary>Spaces, line breaks and dashes are passed over; null when any other sign is not ours.</summary>
    public static byte[]? Read(string text)
    {
        var bytes = new List<byte>();
        var (pending, pendingBits) = (0, 0);
        foreach (var sign in text)
        {
            if (char.IsWhiteSpace(sign) || sign is '-' or '–' or '—' or '\u200B' or '\uFEFF')
                continue;
            var letter = Alphabet.IndexOf(char.ToUpperInvariant(sign) switch
            {
                'O' => '0',
                'I' or 'L' => '1',
                var other => other,
            });
            if (letter < 0)
                return null;
            pending = (pending << BitsPerLetter) | letter;
            pendingBits += BitsPerLetter;
            if (pendingBits < 8)
                continue;
            pendingBits -= 8;
            bytes.Add((byte)(pending >> pendingBits));
            pending &= (1 << pendingBits) - 1;
        }
        return [.. bytes];
    }
}
