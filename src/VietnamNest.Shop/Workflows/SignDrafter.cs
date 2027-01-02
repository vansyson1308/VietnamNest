using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;

namespace VietnamNest.Shop.Workflows;

/// <summary>A sign's parts with what its fonts or drawing had to say.</summary>
internal sealed record DraftedSign(SignBuild Build, IReadOnlyList<Notice> ArtworkNotices);

/// <summary>Turns a request into parts, and remembers the last ones: typing changes one thing at a time.</summary>
internal sealed class SignDrafter(InstalledFonts fonts)
{
    private const int MostArtworks = 16;
    private const int MostBuilds = 48;

    private readonly TextShaper shaper = new(fonts);
    private readonly RecentResults<DrawnSign> artworks = new(MostArtworks);
    private readonly RecentResults<SignBuild> builds = new(MostBuilds);

    /// <summary>What is drawn on the sign, with the names of each letter's loose pieces.</summary>
    private sealed record DrawnSign(SignArtwork Artwork, IReadOnlyList<IReadOnlyList<string>>? PieceNames,
        IReadOnlyList<Notice> Notices);

    /// <param name="codePrefix">Goes in front of part codes, see <see cref="SignBuildOptions.CodePrefix"/>.</param>
    public DraftedSign Draft(SignSpec spec, PriceState prices, string codePrefix, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        var drawn = Draw(spec);
        cancel.ThrowIfCancellationRequested();
        // Neither changes a part: the name is only shown, and parts are for one copy.
        var same = spec with { Name = "", Quantity = 1 };
        var key = ContentKey.Of(same, prices.BuildKey, codePrefix, drawn.Artwork.Glyphs.Count);
        var build = builds.Get(key, () => SignBuilder.Build(same, drawn.Artwork, prices.Book, drawn.PieceNames,
            new SignBuildOptions
            {
                CodePrefix = codePrefix,
                LetterAt = spec.Artwork is not null ? null
                    : (glyph, height) => shaper.LetterAt(spec.Lines[glyph.Line], glyph.Text, height),
                Redraw = spec.Artwork is not null ? null : lines => shaper.Shape(lines).Artwork,
            }));
        cancel.ThrowIfCancellationRequested();
        return new DraftedSign(build with { Spec = spec }, drawn.Notices);
    }

    private DrawnSign Draw(SignSpec spec)
    {
        if (spec.Artwork is { } file)
            return artworks.Get(ContentKey.Of(file), () => Draw(file));
        // A font that is missing may be installed the next moment, so trouble is never remembered.
        var key = ContentKey.Of(spec.Lines);
        var drawn = artworks.Get(key, () => Draw(spec.Lines));
        return drawn.Notices.Count == 0 ? drawn : Draw(spec.Lines);
    }

    private static DrawnSign Draw(ArtworkFile file)
    {
        var shapes = file.Shapes.Select(paths => Region.From(paths)).Where(shape => !shape.IsEmpty).ToList();
        if (shapes.Count == 0)
            return new DrawnSign(new SignArtwork([]), null, []);
        var (left, bottom) = (shapes.Min(shape => shape.MinX), shapes.Min(shape => shape.MinY));
        var height = shapes.Max(shape => shape.MaxY) - bottom;
        var scale = file.HeightMm > 0 ? file.HeightMm / height : 1;
        var glyphs = shapes.Select((shape, i) =>
        {
            var placed = shape.Move(-left, -bottom).Scale(scale);
            return new SignGlyph { Text = $"Hình {i + 1}", Shape = placed, HeightMm = placed.Height };
        });
        return new DrawnSign(new SignArtwork(glyphs.ToList()), null, []);
    }

    private DrawnSign Draw(IReadOnlyList<SignLine> lines)
    {
        var shaped = shaper.Shape(lines);
        var known = new Dictionary<(FontFile Font, string Text), IReadOnlyList<string>>();
        var names = shaped.Artwork.Glyphs.Zip(shaped.Fonts, (glyph, font) =>
        {
            if (!known.TryGetValue((font, glyph.Text), out var named))
                known[(font, glyph.Text)] = named = NamePieces(font, glyph);
            return named;
        }).ToList();
        return new DrawnSign(shaped.Artwork, names, shaped.Notices);
    }

    /// <summary>Empty when the pieces cannot be told apart; they are then numbered.</summary>
    private static IReadOnlyList<string> NamePieces(FontFile font, SignGlyph glyph)
    {
        if (glyph.Text.Length != 1)
            return [];
        try
        {
            return Diacritics.NamePieces(font, glyph.Text[0], glyph.Shape).Select(piece => piece.Name).ToList();
        }
        catch (FontException)
        {
            return [];
        }
    }
}
