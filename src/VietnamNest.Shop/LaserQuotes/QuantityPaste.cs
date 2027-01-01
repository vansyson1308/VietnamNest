namespace VietnamNest.Shop.LaserQuotes;

/// <summary>Matches a pasted list with the table: first rows by name, then whole files.</summary>
internal sealed class QuantityPaste
{
    private readonly Dictionary<string, int> quantities = [];
    private readonly ILookup<string, LaserRow> rowsByName;
    private readonly ILookup<string, LaserFile> filesByName;

    public QuantityPaste(IReadOnlyList<LaserFile> files, IReadOnlyList<QuantityLine> lines)
    {
        rowsByName = files.SelectMany(file => file.Rows).ToLookup(row => QuantityList.Key(row.Name));
        filesByName = files.Where(file => file.Rows.Count > 0).ToLookup(file => QuantityList.Key(file.Name));
        var notFound = new List<string>();
        var unclear = new List<string>();
        foreach (var line in lines)
            (Match(line, files) switch { 0 => notFound, 1 => null, _ => unclear })?.Add(line.Name);

        Files = files.Select(file => file.Rows.Any(row => quantities.ContainsKey(row.Id))
            ? file with { Rows = file.Rows.Select(Filled).ToList() }
            : file).ToList();
        Result = new PasteResult(quantities.Count, notFound, unclear);
    }

    public IReadOnlyList<LaserFile> Files { get; }
    public PasteResult Result { get; }

    /// <summary>How many things the name fits; the quantity is taken only when it is one.</summary>
    private int Match(QuantityLine line, IReadOnlyList<LaserFile> files)
    {
        var key = QuantityList.Key(line.Name);
        if (key.Length == 0)
            return 0;
        var rows = rowsByName[key].ToList();
        if (rows.Count > 0)
            return Take(rows, row => quantities[row.Id] = line.Quantity);
        var named = filesByName[key].ToList();
        if (named.Count == 0)
        {
            // File names often carry more than the list does: "1001" for "1001 thep 3mm x10.dxf".
            named = files.Where(file => file.Rows.Count > 0
                && QuantityList.StartsWithName(file.Name, line.Name)).ToList();
        }
        return Take(named, file =>
        {
            foreach (var row in file.Rows)
                quantities[row.Id] = row.PerDrawing * line.Quantity;
        });
    }

    private static int Take<T>(List<T> found, Action<T> use)
    {
        if (found.Count == 1)
            use(found[0]);
        return found.Count;
    }

    private LaserRow Filled(LaserRow row) => quantities.TryGetValue(row.Id, out var quantity)
        ? row with { Quantity = quantity, QuantityIsGuess = false }
        : row;
}
