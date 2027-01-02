using System.Text.RegularExpressions;
using VietnamNest.Shop.Importing;
using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.LaserQuotes;

/// <summary>What a file name asks for, as far as the price book has it.</summary>
/// <param name="Missing">What the name asks for and the price book lacks, or empty.</param>
public sealed record MaterialGuess(string? Kind, double? ThicknessMm, SheetMaterial? Material, string Missing);

/// <summary>
/// The price book's sheets the way a worker asks for one: first what it is, then how thick. Thicknesses
/// are never rounded to a neighbor.
/// </summary>
public sealed partial class MaterialChoices
{
    private const double SameThicknessMm = 0.001;

    private readonly IReadOnlyList<SheetMaterial> materials;
    private readonly Dictionary<string, List<SheetMaterial>> byKind = [];
    private readonly Dictionary<string, string> kindOfId = [];

    public MaterialChoices(PriceBook prices)
    {
        ArgumentNullException.ThrowIfNull(prices);
        materials = prices.Materials;
        foreach (var group in materials.GroupBy(material => Stem(material.Name)))
        {
            // Two sheets that only differ by color need their own names, or one could never be picked.
            var isClear = group.DistinctBy(material => Math.Round(material.ThicknessMm, 3)).Count() == group.Count();
            foreach (var material in group)
                Add(isClear ? group.Key : material.Name, material);
        }
    }

    /// <summary>In the order of the price book, for example "Mica trong", "Thép SS400".</summary>
    public IReadOnlyList<string> Kinds => [.. byKind.Keys];

    /// <summary>The sheets of one kind, thinnest first.</summary>
    public IReadOnlyList<SheetMaterial> Of(string? kind) =>
        kind is not null && byKind.TryGetValue(kind, out var found) ? found : [];

    public SheetMaterial? Find(string? kind, double? thicknessMm) => thicknessMm is not { } wanted
        ? null
        : Of(kind).FirstOrDefault(material => Math.Abs(material.ThicknessMm - wanted) <= SameThicknessMm);

    public string? KindOf(string? materialId) =>
        materialId is not null && kindOfId.TryGetValue(materialId, out var kind) ? kind : null;

    /// <summary>The sheet that fits a file name best. Always to be confirmed by the shop.</summary>
    public MaterialGuess Guess(string fileName)
    {
        var hints = FileNameHints.Read(fileName);
        if (hints.Family is not { } family)
            return new MaterialGuess(null, hints.ThicknessMm, null, "");

        var words = Words(Path.GetFileNameWithoutExtension(fileName));
        var fitting = byKind.Where(pair => pair.Value.Any(material => material.Family == family))
            .Where(pair => HasGrade(pair.Key, hints.Material))
            .OrderByDescending(pair => Find(pair.Key, hints.ThicknessMm) is not null)
            .ThenByDescending(pair => Words(pair.Key).Count(words.Contains))
            .Select(pair => pair.Key).ToList();
        var said = hints.ThicknessMm is { } thickness
            ? $"{hints.Material} {PriceText.Number(thickness)} mm"
            : hints.Material!;
        if (fitting.Count == 0)
            return new MaterialGuess(null, hints.ThicknessMm, null, said);
        var material = Find(fitting[0], hints.ThicknessMm);
        var isMissing = material is null && hints.ThicknessMm is not null;
        return new MaterialGuess(fitting[0], hints.ThicknessMm, material, isMissing ? said : "");
    }

    private void Add(string kind, SheetMaterial material)
    {
        if (!byKind.TryGetValue(kind, out var sheets))
            byKind.Add(kind, sheets = []);
        var at = sheets.FindIndex(other => other.ThicknessMm > material.ThicknessMm);
        sheets.Insert(at < 0 ? sheets.Count : at, material);
        kindOfId[material.Id] = kind;
    }

    /// <summary>Inox 201 must never pass for 304: the price differs by half.</summary>
    private static bool HasGrade(string kind, string? said)
    {
        var grade = GradePattern().Match(said ?? "");
        return !grade.Success || !GradePattern().IsMatch(kind) || kind.Contains(grade.Value);
    }

    private static string Stem(string name)
    {
        var stem = ThicknessPattern().Replace(name, "").Trim();
        return stem.Length > 0 ? stem : name;
    }

    private static HashSet<string> Words(string text) =>
        [.. WordPattern().Matches(VietnameseText.Plain(text)).Select(match => match.Value)];

    [GeneratedRegex(@"\s*\d+(?:[.,]\d+)?\s*(?:mm|ly|li)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ThicknessPattern();

    [GeneratedRegex(@"(?<!\d)\d{3,4}(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex GradePattern();

    [GeneratedRegex(@"[a-z]+|\d+", RegexOptions.CultureInvariant)]
    private static partial Regex WordPattern();
}
