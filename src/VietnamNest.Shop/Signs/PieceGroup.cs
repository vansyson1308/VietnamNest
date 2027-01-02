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

    private Func<double, Region?>? LetterAt { get; init; }

    // Which piece of its letter it is.
    private int Index { get; init; }

    public PieceUse First => Uses[0];

    /// <summary>The shape once its letter is drawn this many times as high.</summary>
    public Region ShapeAt(double scale)
    {
        if (scale == 1)
            return Shape;
        var scaled = Shape.Scale(scale);
        if (LetterAt?.Invoke(scale * HeightMm)?.Pieces() is not { } pieces || Index >= pieces.Count)
            return scaled;
        var drawn = pieces[Index].Move(-pieces[Index].MinX, -pieces[Index].MinY);
        return AreSame(drawn, scaled, scale * SameWithin) ? drawn : scaled;
    }

    /// <param name="pieceNames">
    /// For each letter, the names of its pieces in the order of <see cref="Region.Pieces"/>.
    /// </param>
    /// <param name="codePrefix">Put in front of every code.</param>
    /// <param name="letterAt">See <see cref="SignBuildOptions.LetterAt"/>.</param>
    public static List<PieceGroup> Find(SignArtwork artwork, IReadOnlyList<IReadOnlyList<string>>? pieceNames,
        string codePrefix = "", Func<SignGlyph, double, Region?>? letterAt = null)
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
                var group = new PieceGroup($"{codePrefix}{glyph + 1}-{i + 1}",
                    piece.Move(-piece.MinX, -piece.MinY), drawn.HeightMm, [use])
                {
                    Index = i,
                    LetterAt = letterAt is null ? null : height => letterAt(drawn, height),
                };
                Add(groups, group);
            }
        }
        return groups;
    }

    public static bool AreSame(Region a, Region b) => AreSame(a, b, SameWithin);

    private static bool AreSame(Region a, Region b, double within)
    {
        var limit = within * a.Perimeter;
        return Math.Abs(a.Width - b.Width) <= within
            && Math.Abs(a.Height - b.Height) <= within
            && Math.Abs(a.Area - b.Area) <= limit
            && a.Area + b.Area - 2 * a.Intersect(b).Area <= limit
            && IsInside(a, b, within) && IsInside(b, a, within);
    }

    // Small areas add up to nothing on a short edge, so how far the edges part is looked at too.
    private static bool IsInside(Region inner, Region outer, double within) =>
        inner.Subtract(outer.Offset(within, CornerStyle.Sharp)).IsEmpty;

    private static void Add(List<PieceGroup> groups, PieceGroup added)
    {
        var same = groups.Find(group => Math.Abs(group.HeightMm - added.HeightMm) < SameWithin
            && AreSame(group.Shape, added.Shape));
        if (same is null)
            groups.Add(added);
        else
            same.Uses.Add(added.First);
    }

    private static IReadOnlyList<string> NamesOf(IReadOnlyList<Region> pieces, IReadOnlyList<string>? given)
    {
        if (given is not null && given.Count == pieces.Count)
            return given;
        var body = pieces.Select((piece, i) => (piece.Area, i)).DefaultIfEmpty().Max().i;
        return pieces.Select((_, i) => i == body ? BodyName : $"mảnh {i + 1}").ToList();
    }
}
