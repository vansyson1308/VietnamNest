using System.Text;
using Clipper2Lib;
using VietnamNest.Shop.Shapes;

namespace VietnamNest.Shop.Fonts;

/// <summary>One separate piece of a letter: the body that stands on the line, or a mark made apart from it.</summary>
public sealed record NamedPiece(Region Shape, string Name, bool IsBody);

/// <summary>
/// Names the separate pieces of a letter, so a shop knows which small part is the "dấu sắc" of which
/// letter. Works by comparing with the plain letter and the single marks in the same font.
/// </summary>
public static class Diacritics
{
    private const string BodyName = "thân chữ";

    // Letters are compared with their capitals drawn this tall, in millimeters.
    private const double CompareHeight = 100;

    // A piece with more than this share of its area on the plain letter is part of the letter.
    private const double BodyShare = 0.4;

    private enum Mark
    {
        Circumflex,
        Breve,
        Horn,
        Bar,
        Acute,
        Grave,
        Hook,
        Tilde,
        Dot,
        DotBelow,
        Other,
    }

    /// <summary>A mark drawn alone, taken from the letter that has only that mark.</summary>
    private sealed record MarkSample(Mark Mark, Region Shape);

    /// <summary>Names every separate piece, left to right as <see cref="Region.Pieces"/> gives them.</summary>
    /// <param name="letter">The letter as typed.</param>
    /// <param name="shape">How it is drawn, at any size and place, but not turned or mirrored.</param>
    public static IReadOnlyList<NamedPiece> NamePieces(FontFile font, char letter, Region shape)
    {
        var pieces = shape.Pieces();
        if (char.IsSurrogate(letter))
            return NameSymbol(letter, pieces);
        var drawing = Draw(font, letter.ToString());
        var (baseLetter, marks) = TakeApart(font, letter);
        var body = Draw(font, BodyLetter(font, baseLetter, marks)) ?? LowestPiece(font, baseLetter);
        if (marks.Count == 0 || pieces.Count == 0 || drawing is null || body is null)
            return NameSymbol(letter, pieces);

        var scale = drawing.Height / shape.Height;
        var compared = pieces.Select(piece => piece.Move(-shape.MinX, -shape.MinY).Scale(scale)
            .Move(drawing.MinX, drawing.MinY)).ToList();
        var bodyIndexes = FindBody(compared, body, out var standingBody);
        var samples = marks.Select(mark => Sample(font, baseLetter, mark, body)).ToList();
        var names = AssignMarks(compared, bodyIndexes, standingBody, samples);
        return pieces.Select((piece, i) => new NamedPiece(piece, NameOf(names[i], bodyIndexes.Contains(i), letter),
            bodyIndexes.Contains(i))).ToList();
    }

    private static Region? Draw(FontFile font, string letter) =>
        LetterComposer.Compose(font, letter)?.Outline.Place(CompareHeight / font.CapHeight, 0, 0).ToRegion();

    private static (char BaseLetter, List<Mark> Marks) TakeApart(FontFile font, char letter)
    {
        if (letter is 'đ' or 'Đ')
            return (letter == 'đ' ? 'd' : 'D', [Mark.Bar]);
        var parts = letter.ToString().Normalize(NormalizationForm.FormD);
        var marks = parts.Skip(1).Select(MarkOf).Order().ToList();
        // An accent replaces the dot of i and j; a dot below does not. Some fonts draw no dot at all.
        if (parts[0] is 'i' or 'j' && marks.TrueForAll(mark => mark == Mark.DotBelow)
            && Draw(font, parts[..1])?.Pieces().Count > 1)
            marks.Insert(0, Mark.Dot);
        return (parts[0], marks);
    }

    private static Mark MarkOf(char combining) => combining switch
    {
        '\u0300' => Mark.Grave,
        '\u0301' => Mark.Acute,
        '\u0302' => Mark.Circumflex,
        '\u0303' => Mark.Tilde,
        '\u0306' => Mark.Breve,
        '\u0309' => Mark.Hook,
        '\u031B' => Mark.Horn,
        '\u0323' => Mark.DotBelow,
        _ => Mark.Other,
    };

    private static string BodyLetter(FontFile font, char baseLetter, List<Mark> marks)
    {
        var losesDot = baseLetter is 'i' or 'j' && marks.Exists(mark => mark != Mark.DotBelow);
        return !losesDot ? baseLetter.ToString() : baseLetter == 'i' ? "\u0131" : "\u0237";
    }

    /// <summary>The stem of an i or j in a font without a dotless one.</summary>
    private static Region? LowestPiece(FontFile font, char letter) =>
        Draw(font, letter.ToString())?.Pieces().MinBy(piece => piece.MinY + piece.MaxY);

    /// <summary>
    /// The pieces that make up the plain letter, and the plain letter moved to where it stands here:
    /// fonts shift it sideways to make room for an accent.
    /// </summary>
    private static HashSet<int> FindBody(List<Region> pieces, Region body, out Region standingBody)
    {
        var main = Enumerable.Range(0, pieces.Count).MaxBy(i => SharedHeight(pieces[i], body) * pieces[i].Area);
        var shifts = new[] { 0, pieces[main].MinX - body.MinX, pieces[main].MaxX - body.MaxX };
        standingBody = shifts.Select(shift => body.Move(shift, 0))
            .MaxBy(moved => moved.Intersect(pieces[main]).Area)!;
        var placed = standingBody;
        return Enumerable.Range(0, pieces.Count)
            .Where(i => i == main || pieces[i].Intersect(placed).Area > BodyShare * pieces[i].Area)
            .ToHashSet();
    }

    private static double SharedHeight(Region piece, Region body) =>
        Math.Max(0, Math.Min(piece.MaxY, body.MaxY) - Math.Max(piece.MinY, body.MinY));

    private static MarkSample Sample(FontFile font, char baseLetter, Mark mark, Region body)
    {
        var letter = mark switch
        {
            Mark.Bar => baseLetter == 'd' ? "đ" : "Đ",
            Mark.Dot => baseLetter.ToString(),
            _ => (baseLetter + CombiningCharacter(mark)).Normalize(NormalizationForm.FormC),
        };
        if (mark == Mark.Other || Draw(font, letter)?.Pieces() is not { Count: > 0 } pieces)
            return new MarkSample(mark, Region.Empty);
        var bodyIndexes = FindBody(pieces.ToList(), body, out var standingBody);
        var loose = pieces.Where((_, i) => !bodyIndexes.Contains(i)).ToList();
        if (loose.Count > 0)
            return new MarkSample(mark, Region.UnionAll(loose));
        // Joined to the letter: what stands out of it, without the slivers of a slightly different outline.
        var rest = Region.UnionAll(pieces).Subtract(standingBody.Offset(1));
        return new MarkSample(mark, rest.Pieces().MaxBy(piece => piece.Area) ?? Region.Empty);
    }

    private static string CombiningCharacter(Mark mark) => mark switch
    {
        Mark.Grave => "\u0300",
        Mark.Acute => "\u0301",
        Mark.Circumflex => "\u0302",
        Mark.Tilde => "\u0303",
        Mark.Breve => "\u0306",
        Mark.Hook => "\u0309",
        Mark.Horn => "\u031B",
        Mark.DotBelow => "\u0323",
        _ => "",
    };

    /// <summary>The marks in each piece. Every mark is somewhere, and every loose piece has one.</summary>
    private static List<Mark>[] AssignMarks(List<Region> pieces, HashSet<int> bodyIndexes, Region body,
        List<MarkSample> samples)
    {
        var names = pieces.Select(_ => new List<Mark>()).ToArray();
        var main = bodyIndexes.MaxBy(i => pieces[i].Area);
        var loose = Enumerable.Range(0, pieces.Count).Where(i => !bodyIndexes.Contains(i)).ToList();
        var waiting = samples.Where(sample => sample.Mark != Mark.DotBelow).ToList();

        if (waiting.Count < samples.Count)
        {
            var below = loose.Where(i => pieces[i].MinY + pieces[i].MaxY < 0).ToList();
            foreach (var i in below.DefaultIfEmpty(main))
                names[i].Add(Mark.DotBelow);
            loose.RemoveAll(below.Contains);
        }
        if (waiting.Count == 0)
            return names;

        var excess = bodyIndexes.Sum(i => pieces[i].Area) - body.Area;
        var homes = BestHomes(loose.ConvertAll(i => pieces[i]), waiting, excess);
        for (var m = 0; m < waiting.Count; m++)
            names[homes[m] < 0 ? main : loose[homes[m]]].Add(waiting[m].Mark);
        foreach (var i in loose.Where(i => names[i].Count == 0))
            names[i].Add(waiting.MinBy(sample => Mismatch(pieces[i], sample.Shape))!.Mark);
        return names;
    }

    /// <summary>
    /// Tries every way to share the marks among the loose pieces and the letter itself (-1), and keeps the
    /// one whose sizes and shapes fit best. There are at most three marks.
    /// </summary>
    private static int[] BestHomes(List<Region> loose, List<MarkSample> marks, double excess)
    {
        var best = Enumerable.Repeat(-1, marks.Count).ToArray();
        var bestCost = double.MaxValue;
        var choices = loose.Count + 1;
        var combinations = (int)Math.Pow(choices, marks.Count);
        for (var n = 0; n < combinations; n++)
        {
            var homes = new int[marks.Count];
            for (var (m, rest) = (0, n); m < homes.Length; m++, rest /= choices)
                homes[m] = rest % choices - 1;
            var used = homes.Where(home => home >= 0).Distinct().Count();
            if (used < Math.Min(loose.Count, marks.Count))
                continue;
            var cost = Cost(loose, marks, homes, excess);
            if (cost < bestCost)
                (best, bestCost) = (homes, cost);
        }
        return best;
    }

    private static double Cost(List<Region> loose, List<MarkSample> marks, int[] homes, double excess)
    {
        const double joined = 0.5;
        var cost = 0.0;
        for (var i = 0; i < loose.Count; i++)
        {
            var here = marks.Where((_, m) => homes[m] == i).ToList();
            if (here.Count == 1)
                cost += Mismatch(loose[i], here[0].Shape);
            else if (here.Count > 1)
                cost += joined + LogRatio(loose[i].Area, here.Sum(sample => sample.Shape.Area));
        }
        var inBody = marks.Where((_, m) => homes[m] < 0).Sum(sample => sample.Shape.Area);
        return cost + Math.Abs(excess - inBody) / Math.Max(1, marks.Sum(sample => sample.Shape.Area));
    }

    /// <summary>Zero for the same drawing at the same size; compares size and, stretched to one box, shape.</summary>
    private static double Mismatch(Region piece, Region sample)
    {
        if (sample.IsEmpty || piece.IsEmpty)
            return 1;
        var size = LogRatio(piece.Width, sample.Width) + LogRatio(piece.Height, sample.Height);
        var (a, b) = (ToUnitBox(piece), ToUnitBox(sample));
        var shared = a.Intersect(b).Area;
        return size / 2 + 1 - shared / Math.Max(1, a.Area + b.Area - shared);
    }

    private static Region ToUnitBox(Region region)
    {
        var (width, height) = (Math.Max(1e-3, region.Width), Math.Max(1e-3, region.Height));
        var paths = new PathsD(region.Paths.Select(path => new PathD(path.Select(p => new PointD(
            (p.x - region.MinX) * CompareHeight / width, (p.y - region.MinY) * CompareHeight / height)))));
        return Region.From(paths);
    }

    private static double LogRatio(double a, double b) => Math.Abs(Math.Log(Math.Max(1e-3, a) / Math.Max(1e-3, b)));

    private static string NameOf(List<Mark> marks, bool isBody, char letter)
    {
        var names = marks.Order().Select(mark => NameOf(mark, letter)).ToList();
        if (isBody)
            names.Insert(0, BodyName);
        return names.Count == 1 ? names[0] : $"{string.Join(", ", names.Take(names.Count - 1))} và {names[^1]}";
    }

    private static string NameOf(Mark mark, char letter) => mark switch
    {
        Mark.Circumflex => "mũ",
        Mark.Breve => "trăng",
        Mark.Horn => "móc",
        Mark.Bar => $"gạch ngang chữ {letter}",
        Mark.Acute => "dấu sắc",
        Mark.Grave => "dấu huyền",
        Mark.Hook => "dấu hỏi",
        Mark.Tilde => "dấu ngã",
        Mark.DotBelow => "dấu nặng",
        Mark.Dot => "jJ".Contains(letter) ? "chấm trên j" : "chấm trên i",
        _ => "dấu",
    };

    /// <summary>Names the pieces of a character without Vietnamese marks: punctuation, digits, %.</summary>
    private static List<NamedPiece> NameSymbol(char letter, IReadOnlyList<Region> pieces)
    {
        if (pieces.Count == 0)
            return [];
        var largest = pieces.MaxBy(piece => piece.Area)!;
        var names = SymbolNames(letter, pieces, largest);
        return pieces.Select((piece, i) => new NamedPiece(piece, names[i], ReferenceEquals(piece, largest))).ToList();
    }

    private static string[] SymbolNames(char letter, IReadOnlyList<Region> pieces, Region largest)
    {
        switch (letter, pieces.Count)
        {
            case (_, 1):
                return [BodyName];
            case (':', 2):
                return Stacked("chấm dưới", "chấm trên");
            case (';', 2):
                return Stacked("phẩy dưới", "chấm trên");
            case ('!' or '?', 2):
                return Stacked("chấm dưới", "nét trên");
            case ('=', 2):
                return Stacked("gạch dưới", "gạch trên");
            case ('"' or '“' or '”' or '„' or '«' or '»', 2):
                return ["nháy trái", "nháy phải"];
            case ('…', _):
                return pieces.Select((_, i) => $"chấm {i + 1}").ToArray();
            case ('%', 3):
                return pieces.Select(piece => IsTallest(piece) ? "gạch chéo"
                    : IsLeftOfMiddle(piece) ? "vòng trái" : "vòng phải").ToArray();
            case ('÷', 3):
                return pieces.Select(piece => ReferenceEquals(piece, largest) ? "gạch ngang"
                    : piece.MinY < largest.MinY ? "chấm dưới" : "chấm trên").ToArray();
            case ('©' or '®', _):
                return pieces.Select(piece => IsTallest(piece) ? "vòng ngoài" : "chữ bên trong").ToArray();
            default:
                return pieces.Select(piece => ReferenceEquals(piece, largest) ? BodyName : "mảnh rời").ToArray();
        }

        string[] Stacked(string lower, string upper) =>
            pieces[0].MinY + pieces[0].MaxY < pieces[1].MinY + pieces[1].MaxY ? [lower, upper] : [upper, lower];

        bool IsTallest(Region piece) => ReferenceEquals(piece, pieces.MaxBy(other => other.Height));

        bool IsLeftOfMiddle(Region piece) =>
            piece.MinX + piece.MaxX < pieces.Min(other => other.MinX) + pieces.Max(other => other.MaxX);
    }
}
