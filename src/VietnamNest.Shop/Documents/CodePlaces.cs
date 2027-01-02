using Clipper2Lib;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Documents;

/// <summary>Where the code of one piece is printed on the install template.</summary>
/// <param name="Middle">In sign coordinates.</param>
/// <param name="PointsTo">On the piece, when the code stands too far from it to be plain.</param>
internal sealed record CodePlace(string Text, TextStyle Style, PointD Middle, PointD? PointsTo = null);

/// <summary>
/// Gives every loose piece a place for its code: inside it, as large as fits clear of its holes, else beside it,
/// where no other piece or code stands.
/// </summary>
internal static class CodePlaces
{
    // A roll hangs on a wall and is read standing; an office sheet is read at the table.
    private static readonly double[] Sizes = [30, 22, 16, 12, 9];

    private const double Clearance = 0.8;
    private const double FirstStep = 2;
    private const double Step = 3;
    private const double Furthest = 80;

    // Further from its piece than this, a code gets a line to it.
    private const double PlainlyNear = 4;

    /// <summary>No code stands further from its piece than this, its own length included.</summary>
    public const double Reach = Furthest + 60;

    /// <returns>In the order of the pieces; null for one without a code.</returns>
    public static IReadOnlyList<CodePlace?> Find(IReadOnlyList<SignPiece> pieces,
        IReadOnlyList<IReadOnlyList<PointD>> holes, Bounds paper)
    {
        var places = pieces.Select((piece, i) => piece.Code.Length == 0 ? null : Inside(piece, holes[i])).ToList();
        var taken = places.OfType<CodePlace>().Select(BoxOf).ToList();
        for (var i = 0; i < pieces.Count; i++)
        {
            if (pieces[i].Code.Length == 0 || places[i] is not null)
                continue;
            var place = Beside(pieces[i], pieces, taken, paper);
            places[i] = place;
            taken.Add(BoxOf(place));
        }
        return places;
    }

    private static string TextOf(SignPiece piece) => piece.IsWhole ? piece.Code : $"{piece.Code} {piece.Name}";

    private static Bounds BoxOf(CodePlace place) => BoxAt(place.Middle, place.Text, place.Style);

    private static Bounds BoxAt(PointD middle, string text, TextStyle style)
    {
        var (width, height) = (PrintText.Width(text, style), style.CapitalMm);
        return new Bounds(middle.x - width / 2, middle.y - height / 2, middle.x + width / 2, middle.y + height / 2);
    }

    private static CodePlace? Inside(SignPiece piece, IReadOnlyList<PointD> holes)
    {
        var text = TextOf(piece);
        foreach (var points in Sizes)
        {
            var style = new TextStyle(points, true, Ink.Black);
            if (InnerSpot.ForText(piece.Shape, PrintText.Width(text, style), style.CapitalMm, holes) is { } spot)
                return new CodePlace(text, style, spot);
        }
        return null;
    }

    private static CodePlace Beside(SignPiece piece, IReadOnlyList<SignPiece> pieces, List<Bounds> taken, Bounds paper)
    {
        var text = TextOf(piece);
        var style = new TextStyle(Sizes[^1], true, Ink.Black);
        for (var distance = FirstStep; distance <= Furthest; distance += Step)
        {
            foreach (var middle in Around(Bounds.Of(piece.Shape), BoxAt(default, text, style), distance))
            {
                var box = BoxAt(middle, text, style);
                if (IsFree(box.Grow(Clearance), pieces, taken, paper))
                    return new CodePlace(text, style, middle, IsPlainlyOf(piece, box) ? null : Nearest(piece, middle));
            }
        }
        // A sign this crowded has no free paper: the piece's own middle is at least the right place.
        var bounds = Bounds.Of(piece.Shape);
        return new CodePlace(text, style, new((bounds.MinX + bounds.MaxX) / 2, (bounds.MinY + bounds.MaxY) / 2));
    }

    /// <summary>Right, left, above and below, each at the near corner, the middle and the far corner.</summary>
    private static IEnumerable<PointD> Around(Bounds piece, Bounds code, double distance)
    {
        var (aside, over) = (distance + code.Width / 2, distance + code.Height / 2);
        double[] ups = [piece.MaxY - code.Height / 2, (piece.MinY + piece.MaxY) / 2, piece.MinY + code.Height / 2];
        double[] acrosses = [(piece.MinX + piece.MaxX) / 2, piece.MaxX, piece.MinX];
        return ups.Select(y => new PointD(piece.MaxX + aside, y))
            .Concat(ups.Select(y => new PointD(piece.MinX - aside, y)))
            .Concat(acrosses.Select(x => new PointD(x, piece.MaxY + over)))
            .Concat(acrosses.Select(x => new PointD(x, piece.MinY - over)));
    }

    private static bool IsFree(Bounds box, IReadOnlyList<SignPiece> pieces, List<Bounds> taken, Bounds paper)
    {
        if (box.MinX < paper.MinX || box.MaxX > paper.MaxX || box.MinY < paper.MinY || box.MaxY > paper.MaxY
            || taken.Exists(other => AreOver(box, other)))
            return false;
        var area = AreaOf(box);
        return !pieces.Any(piece => AreOver(box, Bounds.Of(piece.Shape)) && !piece.Shape.Intersect(area).IsEmpty);
    }

    private static bool AreOver(Bounds a, Bounds b) =>
        a.MinX < b.MaxX && a.MaxX > b.MinX && a.MinY < b.MaxY && a.MaxY > b.MinY;

    private static bool IsPlainlyOf(SignPiece piece, Bounds box) =>
        !piece.Shape.Intersect(AreaOf(box.Grow(PlainlyNear))).IsEmpty;

    private static Region AreaOf(Bounds box) => Region.Rectangle(box.MinX, box.MinY, box.Width, box.Height);

    private static PointD Nearest(SignPiece piece, PointD from) => piece.Shape.Paths.SelectMany(path => path)
        .MinBy(point => Math.Pow(point.x - from.x, 2) + Math.Pow(point.y - from.y, 2));
}
