using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace VietnamNest.Shop.Storage;

/// <summary>
/// Photos of customers' houses, kept beside the orders. Each is named after what is in it and never
/// changes, so several orders may use one and it is there before the order is first saved.
/// </summary>
public sealed partial class PhotoStore(ShopFolder folder)
{
    internal const string PlaceName = "anh";

    private string Place => Path.Combine(folder.Orders, PlaceName);

    /// <summary>Keeps a JPEG file and returns the name to put in the order.</summary>
    public string Add(byte[] jpeg)
    {
        ArgumentNullException.ThrowIfNull(jpeg);
        var name = $"{Convert.ToHexStringLower(SHA256.HashData(jpeg))[..24]}.jpg";
        var path = Path.Combine(Place, name);
        using (folder.Lock())
        {
            if (!File.Exists(path) || new FileInfo(path).Length != jpeg.Length)
                AtomicFile.Write(path, stream => stream.Write(jpeg), keepBackup: false);
        }
        return name;
    }

    public byte[] Read(string name)
    {
        if (!IsPhoto(name))
            throw Missing(name, null);
        try
        {
            return File.ReadAllBytes(Path.Combine(Place, name));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw Missing(name, error);
        }
    }

    /// <summary>Also keeps an order file from naming a file anywhere else.</summary>
    internal static bool IsPhoto(string name) => NamePattern().IsMatch(name);

    private static ShopDataException Missing(string name, Exception? cause) => new(DataFault.Missing,
        "Không thấy ảnh mặt tiền của đơn này. Chọn lại ảnh khách gửi.", name, cause);

    [GeneratedRegex("^[0-9a-f]{24}\\.jpg$", RegexOptions.CultureInvariant)]
    private static partial Regex NamePattern();
}
