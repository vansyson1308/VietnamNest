using VietnamNest.Shop.Storage;

namespace VietnamNest.Shop.LaserQuotes;

/// <summary>Keeps the quote being typed, so a power cut or a closed window loses nothing.</summary>
public sealed class LaserDraftStore(ShopFolder folder)
{
    private const int NewestVersion = 1;

    private readonly string path = Path.Combine(folder.Root, "nhap-bao-gia-laser.json");

    /// <summary>The draft left from last time, or null. A draft that cannot be read is no reason to stop.</summary>
    public LaserDraft? Load()
    {
        try
        {
            return ShopJson.Read<LaserDraft>(path, draft => draft.Version, NewestVersion);
        }
        catch (ShopDataException)
        {
            return null;
        }
    }

    /// <exception cref="ShopDataException">The disk refused.</exception>
    public void Save(LaserDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        if (draft.IsEmpty)
            Clear();
        else
            ShopJson.Write(path, draft, keepBackup: false);
    }

    public void Clear() => AtomicFile.TryDelete(path);
}
