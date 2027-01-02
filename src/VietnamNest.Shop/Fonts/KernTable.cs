namespace VietnamNest.Shop.Fonts;

/// <summary>The old pair list of spacing corrections, Microsoft's and Apple's layout of it.</summary>
internal sealed class KernTable
{
    private const int PairsAt = 8;
    private const int PairSize = 6;

    private sealed record PairList(FontData Data, int Count);

    private readonly List<PairList> lists = [];

    public KernTable(FontData table)
    {
        var isApple = table.U16(0) == 1;
        var count = isApple ? table.Offset32(4) : table.U16(2);
        var at = isApple ? 8 : 4;
        for (var i = 0; i < count && at < table.Length; i++)
            at += isApple ? AddApple(table.From(at)) : AddMicrosoft(table.From(at));
    }

    public double Find(int left, int right)
    {
        var total = 0;
        foreach (var list in lists)
            total += Find(list, ((long)left << 16) | (uint)right);
        return total;
    }

    private int AddMicrosoft(FontData data)
    {
        const int horizontal = 0x01;
        const int minimum = 0x02;
        const int crossStream = 0x04;
        var coverage = data.U16(4);
        var isPairList = coverage >> 8 == 0;
        if (isPairList && (coverage & (horizontal | minimum | crossStream)) == horizontal)
            AddPairs(data.From(6));
        // The stored length overflows on long lists, which are always the last.
        return isPairList ? Math.Max(data.U16(2), 6 + PairsAt + PairSize * data.U16(6)) : Math.Max(6, data.U16(2));
    }

    private int AddApple(FontData data)
    {
        const int verticalCrossOrVariation = 0xE000;
        var coverage = data.U16(4);
        if ((coverage & 0xFF) == 0 && (coverage & verticalCrossOrVariation) == 0)
            AddPairs(data.From(8));
        return Math.Max(8, data.Offset32(0));
    }

    private void AddPairs(FontData data) =>
        lists.Add(new PairList(data, Math.Min(data.U16(0), Math.Max(0, data.Length - PairsAt) / PairSize)));

    private static int Find(PairList list, long wanted)
    {
        var (low, high) = (0, list.Count - 1);
        while (low <= high)
        {
            var middle = (low + high) / 2;
            var pair = (long)list.Data.U32(PairsAt + PairSize * middle);
            if (pair == wanted)
                return list.Data.I16(PairsAt + PairSize * middle + 4);
            if (pair < wanted)
                low = middle + 1;
            else
                high = middle - 1;
        }
        return 0;
    }
}
