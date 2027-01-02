namespace VietnamNest.Shop.Signs;

/// <summary>What one connected piece of a letter can take, such as a tone mark.</summary>
public sealed record PieceAnalysis
{
    /// <summary>"thân chữ", "dấu hỏi".</summary>
    public required string Name { get; init; }

    public required double NarrowestStrokeMm { get; init; }

    /// <summary>The width of most of the piece's strokes.</summary>
    public required double TypicalStrokeMm { get; init; }

    /// <summary>
    /// The smallest letter height at which this piece can be built and, in a lit sign, lit evenly. Null when
    /// no sensible size will do with this LED module.
    /// </summary>
    public required double? SmallestHeightMm { get; init; }
}

/// <summary>How narrow one letter gets and how small it can be made in the chosen construction.</summary>
public sealed record LetterAnalysis
{
    public required int Glyph { get; init; }
    public required string Text { get; init; }
    public IReadOnlyList<PieceAnalysis> Pieces { get; init; } = [];
    public int PieceCount => Pieces.Count;
    public double NarrowestStrokeMm => Pieces.Select(piece => piece.NarrowestStrokeMm).DefaultIfEmpty().Min();

    /// <summary>The height at which every piece works; null when one piece never does.</summary>
    public double? SmallestHeightMm => Pieces.All(piece => piece.SmallestHeightMm is not null)
        ? Pieces.Select(piece => piece.SmallestHeightMm).DefaultIfEmpty(0).Max()
        : null;
}
