using System.Globalization;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs;

/// <summary>Names parts and letters the way a shop says them.</summary>
internal static class PartNames
{
    private const int MostListed = 4;
    private const string ListSeparator = "; ";

    /// <summary>"Mặt chữ Ế, dấu sắc". Letters that share the part are listed after the first.</summary>
    public static string OfPart(string layer, PieceGroup group) =>
        $"{layer} {List(group.Uses.Select(InName).Distinct().ToList(), ListSeparator)}";

    /// <summary>"Thành chữ O, vòng ngoài"; after a list of letters the detail goes in brackets.</summary>
    public static string OfPart(string layer, PieceGroup group, string detail)
    {
        var name = OfPart(layer, group);
        return name.Contains(ListSeparator, StringComparison.Ordinal) ? $"{name} ({detail})" : $"{name}, {detail}";
    }

    /// <summary>"Mặt chữ Ế, dấu sắc" for one place on the sign.</summary>
    public static string OfPart(string layer, PieceUse use) => $"{layer} {InName(use)}";

    /// <summary>"Dấu hỏi của chữ Ể", or "Chữ E" for a letter's main piece.</summary>
    public static string OfPiece(PieceGroup group)
    {
        var letters = Letters(group.Uses.Select(use => use.Text));
        return Capitalize(group.First.IsBody ? letters : $"{group.First.Name} của {letters}");
    }

    /// <summary>"Chữ A, O, Ê", or "Dấu của chữ Ế, À" when the pieces are marks of several letters.</summary>
    public static string OfPieces(IEnumerable<PieceGroup> pieces)
    {
        var groups = pieces.ToList();
        if (groups.Count == 1)
            return OfPiece(groups[0]);
        var letters = Letters(groups.SelectMany(group => group.Uses).Select(use => use.Text));
        if (groups.Exists(group => group.First.IsBody))
            return Capitalize(letters);
        var areMarks = groups.TrueForAll(group => IsMark(group.First.Name));
        return areMarks ? $"Dấu của {letters}" : $"Mảnh rời của {letters}";
    }

    private static bool IsMark(string name) =>
        name.StartsWith("dấu", StringComparison.Ordinal) || name.StartsWith("mũ", StringComparison.Ordinal)
        || name.StartsWith("trăng", StringComparison.Ordinal) || name.StartsWith("chấm", StringComparison.Ordinal);

    /// <summary>"chữ A, O, Ê".</summary>
    public static string Letters(IEnumerable<string> texts)
    {
        var nouns = texts.Select(Noun).Distinct().ToList();
        var kind = nouns[0][..(nouns[0].IndexOf(' ') + 1)];
        var rest = nouns.Skip(1).Select(noun => kind.Length > 0 && noun.StartsWith(kind, StringComparison.Ordinal)
            ? noun[kind.Length..]
            : noun);
        return List([nouns[0], .. rest], ", ");
    }

    public static string OfLayer(LayerRole role) => role switch
    {
        LayerRole.Face => "Mặt",
        LayerRole.Rim => "Viền",
        LayerRole.Back => "Đáy",
        LayerRole.Core => "Lõi",
        LayerRole.Panel => "Tấm nền",
        _ => "Mica độn",
    };

    /// <summary>The letter that stands for a layer in part codes.</summary>
    public static char CodeOf(LayerRole role) => role switch
    {
        LayerRole.Face => 'M',
        LayerRole.Rim => 'V',
        LayerRole.Back => 'D',
        LayerRole.Core => 'L',
        LayerRole.Panel => 'N',
        _ => 'K',
    };

    public static string Mm(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    public static string Capitalize(string text) =>
        text.Length == 0 ? text : char.ToUpper(text[0], CultureInfo.InvariantCulture) + text[1..];

    private static string InName(PieceUse use) =>
        use.IsWhole ? Noun(use.Text) : $"{Noun(use.Text)}, {use.Name}";

    private static string Noun(string text)
    {
        if (new StringInfo(text).LengthInTextElements != 1)
            return text.Length == 0 ? "hình" : char.ToLower(text[0], CultureInfo.InvariantCulture) + text[1..];
        if (char.IsDigit(text[0]))
            return $"số {text}";
        return char.IsLetter(text[0]) ? $"chữ {text}" : NameOfMark(text);
    }

    /// <summary>A bare comma is overlooked in a sentence, so marks that have a name go by it.</summary>
    private static string NameOfMark(string text) => text switch
    {
        "," => "dấu phẩy",
        "." => "dấu chấm câu",
        ":" => "dấu hai chấm",
        ";" => "dấu chấm phẩy",
        "!" => "dấu chấm than",
        "?" => "dấu chấm hỏi",
        "-" or "–" or "—" => "dấu gạch ngang",
        "'" or "’" or "‘" => "dấu nháy",
        "\"" or "“" or "”" => "dấu ngoặc kép",
        _ => $"ký hiệu {text}",
    };

    private static string List(List<string> names, string separator) => names.Count <= MostListed
        ? string.Join(separator, names)
        : $"{string.Join(separator, names.Take(MostListed))} và {names.Count - MostListed} chỗ khác";
}
