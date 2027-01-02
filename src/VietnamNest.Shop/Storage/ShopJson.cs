using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VietnamNest.Shop.Storage;

/// <summary>
/// How shop data is written. A field this version does not know is an error, never dropped: the file
/// came from a newer app, and saving it again would lose that field.
/// </summary>
public static class ShopJson
{
    private const int ReadAttempts = 4;

    public static JsonSerializerOptions Options { get; } = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        IgnoreReadOnlyProperties = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters =
        {
            new JsonStringEnumConverter(),
            new PathConverter(),
            new PathsConverter(),
            new RegionConverter(),
            new CutPlanConverter(),
        },
    };

    internal static void Write<T>(string path, T value, bool keepBackup = true) =>
        AtomicFile.Write(path, stream => JsonSerializer.Serialize(stream, value, Options), keepBackup);

    /// <summary>Reads a file whole, or says in Vietnamese why it cannot be used.</summary>
    internal static T Read<T>(string path, Func<T, int> versionOf, int newestVersion) where T : class
    {
        var bytes = ReadBytes(path);
        try
        {
            var value = JsonSerializer.Deserialize<T>(bytes, Options);
            if (value is not null && versionOf(value) <= newestVersion)
                return value;
            throw value is null ? Damaged(path, null) : Newer(path, null);
        }
        catch (Exception error) when (error is not ShopDataException)
        {
            throw IsJson(bytes) ? Newer(path, error) : Damaged(path, error);
        }
    }

    /// <summary>Tries a few times: another window may be replacing the file at this moment.</summary>
    private static byte[] ReadBytes(string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return ReadAll(path);
            }
            catch (Exception error) when (attempt < ReadAttempts && MayPass(error, path))
            {
                Thread.Sleep(20 * attempt);
            }
            catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
            {
                throw new ShopDataException(DataFault.Missing, $"Không thấy file {Path.GetFileName(path)}.", path,
                    error);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                throw new ShopDataException(DataFault.Blocked,
                    $"Không mở được file {Path.GetFileName(path)}. "
                    + "File đang bị chương trình khác giữ hoặc không cho đọc.",
                    path, error);
            }
        }
    }

    private static bool MayPass(Exception error, string path) => error switch
    {
        FileNotFoundException => File.Exists(path + AtomicFile.BackupExtension),
        DirectoryNotFoundException => false,
        _ => error is IOException or UnauthorizedAccessException,
    };

    private static byte[] ReadAll(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        // Notepad may put a byte order mark in front, which JSON does not allow.
        return bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? bytes[Encoding.UTF8.Preamble.Length..] : bytes;
    }

    private static bool IsJson(byte[] bytes)
    {
        try
        {
            using var document = JsonDocument.Parse(bytes);
            return document.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static ShopDataException Damaged(string path, Exception? cause) => new(DataFault.Damaged,
        $"File {Path.GetFileName(path)} bị hỏng, không đọc được. File vẫn để nguyên tại {path}.", path, cause);

    private static ShopDataException Newer(string path, Exception? cause) => new(DataFault.Newer,
        $"File {Path.GetFileName(path)} có dữ liệu mà bản này không hiểu, thường do bản mới hơn lưu. "
        + "Cập nhật VietnamNest rồi mở lại. File vẫn để nguyên.", path, cause);
}
