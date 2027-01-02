using System.Text.RegularExpressions;
using VietnamNest.Shop.Orders;

namespace VietnamNest.Shop.Storage;

/// <summary>An order that was being worked on and never saved.</summary>
public sealed record OrderDraft(string Key, DateTime SavedAt, Order Order);

/// <summary>
/// Copies of orders being edited, so a power cut loses a minute and not an evening. A draft is not an
/// order: it takes no number, appears in no list and goes in no backup.
/// </summary>
public sealed partial class DraftStore(ShopFolder folder)
{
    private const int NewestVersion = 1;
    private const string Extension = ".json";

    /// <summary>A draft nobody came back to in this time is let go.</summary>
    private static readonly TimeSpan Kept = TimeSpan.FromDays(30);

    private string Place => Path.Combine(folder.Root, "nhap");

    /// <summary>
    /// Writes or replaces a draft. Call it every half minute while something changed, from any thread.
    /// </summary>
    /// <param name="key">The same for one piece of work: an order's id, or a new one made when the page opens.</param>
    public void Save(string key, Order order) =>
        ShopJson.Write(PathOf(key), new OrderDraft(key, folder.Now, order), keepBackup: false);

    /// <summary>Call it when the order is saved or the user throws the work away.</summary>
    public void Remove(string key) => AtomicFile.TryDelete(PathOf(key));

    /// <summary>Drafts left by a crash or a power cut, newest first. Broken ones are passed over.</summary>
    public IReadOnlyList<OrderDraft> List()
    {
        if (!Directory.Exists(Place))
            return [];
        var drafts = new List<OrderDraft>();
        foreach (var path in Directory.GetFiles(Place, "*" + Extension))
        {
            if (Read(path) is not { } draft)
                continue;
            if (folder.Now - draft.SavedAt > Kept)
                AtomicFile.TryDelete(path);
            else
                drafts.Add(draft);
        }
        return [.. drafts.OrderByDescending(draft => draft.SavedAt)];
    }

    private static OrderDraft? Read(string path)
    {
        try
        {
            return ShopJson.Read<OrderDraft>(path, draft => draft.Order.Version, NewestVersion);
        }
        catch (ShopDataException)
        {
            return null;
        }
    }

    private string PathOf(string key) => KeyPattern().IsMatch(key)
        ? Path.Combine(Place, key + Extension)
        : throw new ArgumentException("A draft key is made of letters, digits and dashes.", nameof(key));

    [GeneratedRegex("^[A-Za-z0-9-]{1,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyPattern();
}
