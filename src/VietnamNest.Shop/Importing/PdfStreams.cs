using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using PdfSharp.Pdf;

namespace VietnamNest.Shop.Importing;

/// <summary>Unpacks PDF streams without letting a small file grow past a limit.</summary>
internal static class PdfStreams
{
    public static byte[] Unpack(PdfDictionary dictionary, int limit)
    {
        if (dictionary.Stream is not { } stream)
            return [];
        var packed = stream.Value;
        if (FilterName(dictionary) is not ("/FlateDecode" or "/Fl") || dictionary.Elements["/DecodeParms"] != null)
            return stream.UnfilteredValue;

        using var unpacked = new MemoryStream();
        try
        {
            using var source = new ZLibStream(new MemoryStream(packed), CompressionMode.Decompress);
            var buffer = new byte[81920];
            int read;
            while ((read = source.Read(buffer)) > 0)
            {
                if (unpacked.Length + read > limit)
                    throw new ImportStoppedException("File PDF bung ra quá lớn. Xóa bớt phần không cắt rồi lưu lại.");
                unpacked.Write(buffer, 0, read);
            }
        }
        catch (InvalidDataException)
        {
            // A damaged tail: what came before it is still good drawing.
        }
        return unpacked.ToArray();
    }

    private static string FilterName(PdfDictionary dictionary)
    {
        var filter = PdfFileReader.Resolve(dictionary.Elements["/Filter"]);
        return filter switch
        {
            PdfName name => name.Value,
            PdfArray { Elements.Count: 1 } list => list.Elements.GetName(0),
            _ => "",
        };
    }
}

/// <summary>Turns the character codes of a PDF font into letters, to name the text that was not converted.</summary>
internal sealed class PdfFontText
{
    private static readonly TimeSpan RegexTime = TimeSpan.FromSeconds(1);

    private static readonly Regex Section = new(@"begin(bfchar|bfrange)(.*?)end\1",
        RegexOptions.CultureInvariant | RegexOptions.Singleline, RegexTime);

    private static readonly Regex Pair = new(@"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>", RegexOptions.CultureInvariant,
        RegexTime);

    private static readonly Regex Range = new(@"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>",
        RegexOptions.CultureInvariant, RegexTime);

    private readonly Dictionary<int, string> letters = [];
    private int codeBytes = 1;

    public static PdfFontText? Read(PdfItem? font, Func<PdfDictionary, byte[]> unpack)
    {
        if (font is not PdfDictionary dictionary
            || PdfFileReader.Resolve(dictionary.Elements["/ToUnicode"]) is not PdfDictionary map)
            return null;

        var text = new PdfFontText { codeBytes = dictionary.Elements.GetName("/Subtype") == "/Type0" ? 2 : 1 };
        try
        {
            text.ReadMap(Encoding.Latin1.GetString(unpack(map)));
        }
        catch (RegexMatchTimeoutException)
        {
            // The letters only name what was left out; the drawing does not depend on them.
        }
        return text;
    }

    public string Decode(byte[] bytes)
    {
        var decoded = new StringBuilder();
        for (var i = 0; i + codeBytes <= bytes.Length; i += codeBytes)
        {
            var code = codeBytes == 2 ? bytes[i] * 256 + bytes[i + 1] : bytes[i];
            decoded.Append(letters.GetValueOrDefault(code, ""));
        }
        return decoded.ToString();
    }

    public static string Plain(byte[] bytes) =>
        new(bytes.Where(code => code is >= 32 and < 127).Select(code => (char)code).ToArray());

    private void ReadMap(string map)
    {
        foreach (Match section in Section.Matches(map))
        {
            if (section.Groups[1].Value == "bfchar")
                AddPairs(section.Groups[2].Value);
            else
                AddRanges(section.Groups[2].Value);
        }
    }

    private void AddPairs(string body)
    {
        foreach (Match match in Pair.Matches(body))
            letters[Code(match.Groups[1].Value)] = Letters(match.Groups[2].Value);
    }

    private void AddRanges(string body)
    {
        foreach (Match match in Range.Matches(body))
        {
            var (first, last) = (Code(match.Groups[1].Value), Code(match.Groups[2].Value));
            var start = Letters(match.Groups[3].Value);
            for (var code = first; start.Length > 0 && code <= Math.Min(last, first + 0xFFFF); code++)
                letters[code] = start[..^1] + (char)(start[^1] + code - first);
        }
    }

    private static int Code(string hex) => Convert.ToInt32(hex.Length > 6 ? hex[^6..] : hex, 16);

    private static string Letters(string hex)
    {
        var text = new StringBuilder();
        for (var i = 0; i + 4 <= hex.Length; i += 4)
            text.Append((char)Convert.ToInt32(hex.Substring(i, 4), 16));
        return text.ToString();
    }
}
