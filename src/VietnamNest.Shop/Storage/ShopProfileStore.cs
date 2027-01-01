using VietnamNest.Shop.Orders;

namespace VietnamNest.Shop.Storage;

/// <summary>The shop's name, address and logo for the top of every print.</summary>
public sealed class ShopProfileStore(ShopFolder folder)
{
    internal const string LogoName = "logo";

    private static readonly string[] LogoExtensions = [".png", ".jpg", ".jpeg"];

    private readonly JsonStore<ShopProfile> store = new(folder, folder.ProfileFile, () => new ShopProfile(), _ => 0, 0);

    /// <summary>The logo path comes back in full, wherever the shop folder now is.</summary>
    public Loaded<ShopProfile> Load()
    {
        var loaded = store.Load();
        return loaded.Value.LogoPath is { Length: > 0 } logo
            ? loaded with { Value = loaded.Value with { LogoPath = Path.Combine(folder.Root, logo) } }
            : loaded;
    }

    /// <summary>A logo inside the shop folder is saved by name only, so backups open on another computer.</summary>
    public void Save(ShopProfile profile)
    {
        var logo = profile.LogoPath;
        var isOurs = logo is { Length: > 0 } && Path.GetDirectoryName(Path.GetFullPath(logo)) == folder.Root;
        store.Save(isOurs ? profile with { LogoPath = Path.GetFileName(logo) } : profile);
    }

    /// <summary>Copies a picture into the shop folder and returns the path to put in the profile.</summary>
    public string ImportLogo(string picturePath)
    {
        var extension = Path.GetExtension(picturePath).ToLowerInvariant();
        if (!LogoExtensions.Contains(extension))
        {
            throw new ShopDataException(DataFault.Blocked, "Logo phải là ảnh PNG hoặc JPG. Chọn ảnh khác.",
                picturePath);
        }
        var target = Path.Combine(folder.Root, LogoName + extension);
        if (Path.GetFullPath(picturePath) == target)
            return target;
        try
        {
            var picture = File.ReadAllBytes(picturePath);
            using (folder.Lock())
                AtomicFile.Write(target, stream => stream.Write(picture), keepBackup: false);
            return target;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new ShopDataException(DataFault.Blocked, "Không mở được ảnh logo. Chọn lại ảnh.", picturePath, error);
        }
    }
}
