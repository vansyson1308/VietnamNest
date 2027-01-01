namespace VietnamNest.Shop.Storage;

/// <summary>
/// Summaries of the order files, so a long list opens without reading every order. It is only a cache:
/// an entry counts while the file's size and time still match, and a lost index is built again.
/// </summary>
internal sealed class OrderIndex(string path)
{
    private const int Version = 1;

    private Dictionary<string, Entry>? entries;

    /// <summary>The summary of a file, or null when it has changed since it was indexed.</summary>
    public OrderSummary? Find(FileInfo file) =>
        Entries.TryGetValue(file.Name, out var entry) && entry.Matches(file) ? entry.Summary : null;

    /// <summary>Replaces the index with what a full listing found.</summary>
    public void Replace(IEnumerable<(FileInfo File, OrderSummary Summary)> orders)
    {
        entries = orders.Select(order => Entry.Of(order.File, order.Summary)).ToDictionary(entry => entry.File);
        try
        {
            ShopJson.Write(path, new Saved(Version, [.. entries.Values]), keepBackup: false);
        }
        catch (ShopDataException)
        {
            // The next listing is slower, nothing more.
        }
    }

    private Dictionary<string, Entry> Entries => entries ??= Read();

    private Dictionary<string, Entry> Read()
    {
        try
        {
            return ShopJson.Read<Saved>(path, saved => saved.Version, Version).Entries
                .ToDictionary(entry => entry.File);
        }
        catch (Exception error) when (error is ShopDataException or ArgumentException or NullReferenceException)
        {
            return [];
        }
    }

    private sealed record Saved(int Version, IReadOnlyList<Entry> Entries);

    private sealed record Entry(string File, long Length, long WrittenTicks, OrderSummary Summary)
    {
        public static Entry Of(FileInfo file, OrderSummary summary) =>
            new(file.Name, file.Length, file.LastWriteTimeUtc.Ticks, summary);

        public bool Matches(FileInfo file) => file.Length == Length && file.LastWriteTimeUtc.Ticks == WrittenTicks;
    }
}
