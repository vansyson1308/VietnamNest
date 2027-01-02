using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs;

/// <summary>One place on the sign where a piece is used.</summary>
/// <param name="Name">The piece's own name, such as "dấu sắc".</param>
/// <param name="IsWhole">True when the letter has no other piece.</param>
/// <param name="IsBody">True for the largest piece of a letter.</param>
internal sealed record PieceUse(int Glyph, string Text, string Name, bool IsWhole, bool IsBody, double X, double Y);

/// <summary>
/// A connected piece and every place it is used. Equal pieces are found by shape, not by character, so one
/// drawing serves them all. The shape starts at (0, 0).
/// </summary>
internal sealed record PieceGroup(string Code, Region Shape, double HeightMm, List<PieceUse> Uses)
{
    /// <summary>What the largest piece of a letter is called.</summary>
    public const string BodyName = "thân chữ";

    // Edges this close are the same edge cut twice.
    private const double SameWithin = 0.02;

    public PieceUse First => Uses[0];

    /// <param name="pieceNames">
    /// For each letter, the names of its pieces in the order of <see cref="Region.Pieces"/>.
    /// </param>
    /// <param name="codePrefix">Put in front of every code.</param>
    public static List<PieceGroup> Find(SignArtwork artwork, IReadOnlyList<IReadOnlyList<string>>? pieceNames,
        string codePrefix = "")
    {
        var groups = new List<PieceGroup>();
        for (var glyph = 0; glyph < artwork.Glyphs.Count; glyph++)
        {
            var drawn = artwork.Glyphs[glyph];
            var pieces = drawn.Shape.Pieces();
            var names = NamesOf(pieces, pieceNames?.ElementAtOrDefault(glyph));
            var body = pieces.Count == 0 ? null : pieces.MaxBy(piece => piece.Area);
            for (var i = 0; i < pieces.Count; i++)
            {
                var piece = pieces[i];
                var use = new PieceUse(glyph, drawn.Text, names[i], pieces.Count == 1, piece == body,
                    piece.MinX, piece.MinY);
                Add(groups, piece.Move(-piece.MinX, -piece.MinY), drawn.HeightMm, use,
                    $"{codePrefix}{glyph + 1}-{i + 1}");
            }
        }
        return groups;
    }

    public static bool AreSame(Region a, Region b)
    {
        var limit = SameWithin * a.Perimeter;
        return Math.Abs(a.Width - b.Width) <= SameWithin
            && Math.Abs(a.Height - b.Height) <= SameWithin
            && Math.Abs(a.Area - b.Area) <= limit
            && a.Area + b.Area - 2 * a.Intersect(b).Area <= limit;
    }

    private static void Add(List<PieceGroup> groups, Region shape, double height, PieceUse use, string code)
    {
        var same = groups.Find(group => Math.Abs(group.HeightMm - height) < SameWithin && AreSame(group.Shape, shape));
        if (same is null)
            groups.Add(new PieceGroup(code, shape, height, [use]));
        else
            same.Uses.Add(use);
    }

    private static IReadOnlyList<string> NamesOf(IReadOnlyList<Region> pieces, IReadOnlyList<string>? given)
    {
        if (given is not null && given.Count == pieces.Count)
            return given;
        var body = pieces.Select((piece, i) => (piece.Area, i)).DefaultIfEmpty().Max().i;
        return pieces.Select((_, i) => i == body ? BodyName : $"mảnh {i + 1}").ToList();
    }
}
