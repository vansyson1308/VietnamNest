using System.Numerics;
using Clipper2Lib;

namespace VietnamNest.Shop.Fonts;

/// <summary>
/// The parts of GPOS a sign needs for Latin letters: spacing between pairs, and where a combining
/// mark sits on a letter or on another mark.
/// </summary>
internal sealed class PositionTable
{
    private const int PairType = 2;
    private const int MarkToBaseType = 4;
    private const int MarkToMarkType = 6;
    private const int ExtensionType = 9;

    private sealed record Subtable(int Type, FontData Data);

    private readonly FontData table;
    private readonly FontData lookups;
    private readonly List<List<Subtable>> pairs;
    private readonly List<List<Subtable>> marksOnLetters;
    private readonly List<List<Subtable>> marksOnMarks;

    public PositionTable(FontData table)
    {
        this.table = table;
        lookups = table.From(table.U16(8));
        pairs = LookupsOf("kern", PairType);
        marksOnLetters = LookupsOf("mark", MarkToBaseType);
        marksOnMarks = LookupsOf("mkmk", MarkToMarkType);
    }

    public bool HasPairs => pairs.Count > 0;

    /// <summary>What to add to the left glyph's advance.</summary>
    public double Kerning(int left, int right)
    {
        var total = 0;
        foreach (var lookup in pairs)
        {
            foreach (var subtable in lookup)
            {
                if (PairAdjustment(subtable.Data, left, right) is not { } value)
                    continue;
                total += value;
                break;
            }
        }
        return total;
    }

    /// <summary>Where the mark's origin goes, seen from the letter's origin; null when the font does not say.</summary>
    public PointD? MarkOnLetter(int letter, int mark) => Attach(marksOnLetters, letter, mark);

    public PointD? MarkOnMark(int lower, int mark) => Attach(marksOnMarks, lower, mark);

    private static int? PairAdjustment(FontData data, int left, int right)
    {
        var covered = CoverageIndex(data.From(data.U16(2)), left);
        if (covered < 0)
            return null;
        var firstFormat = data.U16(4);
        var firstSize = 2 * BitOperations.PopCount((uint)firstFormat);
        var valueSize = firstSize + 2 * BitOperations.PopCount((uint)data.U16(6));
        return data.U16(0) switch
        {
            1 => AdjustmentInSet(data.From(data.U16(10 + 2 * covered)), right, firstFormat, valueSize),
            2 => AdjustmentByClass(data, left, right, firstFormat, valueSize),
            _ => null,
        };
    }

    private static int? AdjustmentInSet(FontData set, int right, int format, int valueSize)
    {
        var size = 2 + valueSize;
        var (low, high) = (0, set.U16(0) - 1);
        while (low <= high)
        {
            var middle = (low + high) / 2;
            var glyph = set.U16(2 + size * middle);
            if (glyph == right)
                return AdvanceChange(set, 4 + size * middle, format);
            if (glyph < right)
                low = middle + 1;
            else
                high = middle - 1;
        }
        return null;
    }

    private static int? AdjustmentByClass(FontData data, int left, int right, int format, int valueSize)
    {
        var (leftCount, rightCount) = (data.U16(12), data.U16(14));
        var leftClass = ClassOf(data.From(data.U16(8)), left);
        var rightClass = ClassOf(data.From(data.U16(10)), right);
        if (leftClass >= leftCount || rightClass >= rightCount)
            return null;
        return AdvanceChange(data, 16 + valueSize * (leftClass * rightCount + rightClass), format);
    }

    private static int AdvanceChange(FontData data, int at, int format)
    {
        const int placementX = 0x1;
        const int placementY = 0x2;
        const int advanceX = 0x4;
        if ((format & advanceX) == 0)
            return 0;
        return data.I16(at + 2 * BitOperations.PopCount((uint)format & (placementX | placementY)));
    }

    private static PointD? Attach(List<List<Subtable>> lookups, int target, int mark)
    {
        foreach (var subtable in lookups.SelectMany(lookup => lookup))
        {
            if (Attach(subtable.Data, target, mark) is { } place)
                return place;
        }
        return null;
    }

    private static PointD? Attach(FontData data, int target, int mark)
    {
        var markIndex = CoverageIndex(data.From(data.U16(2)), mark);
        var targetIndex = CoverageIndex(data.From(data.U16(4)), target);
        if (markIndex < 0 || targetIndex < 0)
            return null;
        var classCount = data.U16(6);
        var marks = data.From(data.U16(8));
        var targets = data.From(data.U16(10));
        var markClass = marks.U16(2 + 4 * markIndex);
        if (markClass >= classCount)
            return null;
        var targetAnchor = targets.U16(2 + 2 * (targetIndex * classCount + markClass));
        if (targetAnchor == 0)
            return null;
        var from = Anchor(marks.From(marks.U16(4 + 4 * markIndex)));
        var to = Anchor(targets.From(targetAnchor));
        return new PointD(to.x - from.x, to.y - from.y);
    }

    private static PointD Anchor(FontData data) => new((double)data.I16(2), data.I16(4));

    private static int CoverageIndex(FontData data, int glyph)
    {
        var isRanges = data.U16(0) == 2;
        var size = isRanges ? 6 : 2;
        var (low, high) = (0, data.U16(2) - 1);
        while (low <= high)
        {
            var middle = (low + high) / 2;
            var at = 4 + size * middle;
            var first = data.U16(at);
            var last = isRanges ? data.U16(at + 2) : first;
            if (glyph < first)
                high = middle - 1;
            else if (glyph > last)
                low = middle + 1;
            else
                return isRanges ? data.U16(at + 4) + glyph - first : middle;
        }
        return -1;
    }

    private static int ClassOf(FontData data, int glyph)
    {
        if (data.U16(0) == 1)
        {
            var index = glyph - data.U16(2);
            return index >= 0 && index < data.U16(4) ? data.U16(6 + 2 * index) : 0;
        }
        var (low, high) = (0, data.U16(2) - 1);
        while (low <= high)
        {
            var middle = (low + high) / 2;
            var at = 4 + 6 * middle;
            if (glyph < data.U16(at))
                high = middle - 1;
            else if (glyph > data.U16(at + 2))
                low = middle + 1;
            else
                return data.U16(at + 4);
        }
        return 0;
    }

    private List<List<Subtable>> LookupsOf(string feature, int type)
    {
        var features = table.From(table.U16(6));
        var indexes = new SortedSet<int>();
        foreach (var index in LanguageFeatures())
        {
            if (TagAt(features, 2 + 6 * index) != feature)
                continue;
            var data = features.From(features.U16(2 + 6 * index + 4));
            for (var i = 0; i < data.U16(2); i++)
                indexes.Add(data.U16(4 + 2 * i));
        }
        return indexes.Select(index => ReadLookup(index, type)).Where(lookup => lookup.Count > 0).ToList();
    }

    private List<Subtable> ReadLookup(int index, int type)
    {
        var result = new List<Subtable>();
        if (index >= lookups.U16(0))
            return result;
        var lookup = lookups.From(lookups.U16(2 + 2 * index));
        for (var i = 0; i < lookup.U16(4); i++)
        {
            var found = new Subtable(lookup.U16(0), lookup.From(lookup.U16(6 + 2 * i)));
            if (found.Type == ExtensionType)
                found = new Subtable(found.Data.U16(2), found.Data.From(found.Data.Offset32(4)));
            if (found.Type == type)
                result.Add(found);
        }
        return result;
    }

    /// <summary>Feature numbers of Vietnamese in the Latin script, or the nearest the font has.</summary>
    private List<int> LanguageFeatures()
    {
        var scripts = table.From(table.U16(4));
        var script = FindRecord(scripts, 0, "latn") ?? FindRecord(scripts, 0, "DFLT");
        if (script is not { } data)
            return [];
        var language = FindRecord(data, 2, "VIT ") ?? (data.U16(0) != 0 ? data.From(data.U16(0)) : (FontData?)null);
        if (language is not { } system)
            return [];
        return Enumerable.Range(0, system.U16(4)).Select(i => system.U16(6 + 2 * i)).ToList();
    }

    private static FontData? FindRecord(FontData list, int countAt, string tag)
    {
        for (var i = 0; i < list.U16(countAt); i++)
        {
            var at = countAt + 2 + 6 * i;
            if (TagAt(list, at) == tag)
                return list.From(list.U16(at + 4));
        }
        return null;
    }

    private static string TagAt(FontData data, int at) => System.Text.Encoding.Latin1.GetString(data.Span(at, 4));
}
