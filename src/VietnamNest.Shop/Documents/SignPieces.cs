using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Documents;

/// <summary>One loose piece where it stands on the sign, with the code engraved on its back.</summary>
/// <param name="Code">Empty for a letter cut out of a panel, which leaves no piece.</param>
/// <param name="Name">"thân chữ", "dấu sắc".</param>
internal sealed record SignPiece(string Code, string Name, int Glyph, bool IsWhole, bool IsBody,
    Region Shape);

/// <summary>The pieces of a sign, named as its parts are.</summary>
internal sealed class SignPieces
{
    private SignPieces(IReadOnlyList<PieceGroup> groups) => Groups = groups;

    /// <summary>One for each distinct piece.</summary>
    public IReadOnlyList<PieceGroup> Groups { get; }

    /// <summary>Every piece in its own place, from the left.</summary>
    public IReadOnlyList<SignPiece> Placed => Groups
        .SelectMany(group => group.Uses.Select(use =>
            new SignPiece(group.Code, use.Name, use.Glyph, use.IsWhole, use.IsBody,
                group.Shape.Move(use.X, use.Y))))
        .OrderBy(piece => piece.Glyph).ThenByDescending(piece => piece.Shape.Area)
        .ToList();

    public static SignPieces Of(SignBuild sign)
    {
        var names = sign.Letters.Select(letter => letter.Pieces.Select(piece => piece.Name).ToList()).ToList();
        var groups = PieceGroup.Find(sign.Artwork, names);
        // A name on the wrong piece is worse than a plain number.
        var misnamed = groups.SelectMany(group => group.Uses)
            .Any(use => !use.IsBody && use.Name == PieceGroup.BodyName);
        if (misnamed)
            groups = PieceGroup.Find(sign.Artwork, null);
        // Letters cut out of a panel are holes: no piece carries a code of theirs.
        if (sign.Spec.Construction.IsPanel)
            return new SignPieces(groups.Select(group => group with { Code = "" }).ToList());
        var prefix = PrefixOf(sign.Parts);
        return new SignPieces(groups.Select(group => group with { Code = prefix + group.Code }).ToList());
    }

    /// <summary>"B" in "B3-1-M": which sign of the order it is, when there is more than one.</summary>
    private static string PrefixOf(IReadOnlyList<CutPart> parts) => parts
        .Select(part => (part.Id, Letters: string.Concat(part.Id.TakeWhile(char.IsAsciiLetterUpper))))
        .Where(code => code.Id.Length > code.Letters.Length && char.IsAsciiDigit(code.Id[code.Letters.Length]))
        .Select(code => code.Letters)
        .FirstOrDefault("");
}
