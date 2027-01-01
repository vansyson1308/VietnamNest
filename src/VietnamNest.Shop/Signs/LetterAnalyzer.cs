using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Signs;

/// <summary>Answers "how small can this letter be" without building the sign.</summary>
public static class LetterAnalyzer
{
    /// <param name="pieceNames">
    /// For each letter, the names of its pieces in the order of <see cref="Region.Pieces"/>.
    /// </param>
    public static IReadOnlyList<LetterAnalysis> Analyze(SignSpec spec, SignArtwork artwork, PriceBook prices,
        IReadOnlyList<IReadOnlyList<string>>? pieceNames = null)
    {
        var groups = PieceGroup.Find(artwork, pieceNames);
        return Summarize(artwork, PieceReading.ReadAll(groups, new SignContext(spec, artwork, prices)));
    }

    internal static IReadOnlyList<LetterAnalysis> Summarize(SignArtwork artwork, IReadOnlyList<PieceReading> readings)
    {
        var pieces = readings
            .SelectMany(reading => reading.Group.Uses.Select(use => (Use: use, Reading: reading)))
            .ToLookup(piece => piece.Use.Glyph);
        return artwork.Glyphs.Select((glyph, i) => new LetterAnalysis
        {
            Glyph = i,
            Text = glyph.Text,
            Pieces = pieces[i].OrderBy(piece => piece.Use.X).Select(piece => new PieceAnalysis
            {
                Name = piece.Use.Name,
                NarrowestStrokeMm = piece.Reading.NarrowestStrokeMm,
                TypicalStrokeMm = piece.Reading.Map.TypicalStroke,
                SmallestHeightMm = piece.Reading.SmallestHeightMm,
            }).ToList(),
        }).ToList();
    }
}
