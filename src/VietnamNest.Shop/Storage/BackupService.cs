using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace VietnamNest.Shop.Storage;

/// <summary>What a backup holds, shown before the shop agrees to restore it.</summary>
public sealed record BackupInfo(DateTime CreatedAt, int OrderCount, int FileCount);

/// <summary>
/// Puts all shop data in one .zip and brings it back. Each file's hash is checked before anything is
/// replaced, and the data replaced is backed up first.
/// </summary>
public sealed class BackupService(ShopFolder folder)
{
    private const int NewestVersion = 1;
    private const string ManifestName = "vietnamnest-sao-luu.json";
    private const long LargestBytes = 4L * 1024 * 1024 * 1024;

    public BackupInfo Create(string zipPath)
    {
        using (folder.Lock())
            return Pack(zipPath);
    }

    /// <summary>Checks a backup from end to end without changing anything.</summary>
    public BackupInfo Check(string zipPath)
    {
        try
        {
            return Open(zipPath, (_, manifest) => InfoOf(manifest));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new ShopDataException(DataFault.Blocked, $"Không đọc được {Path.GetFileName(zipPath)}. "
                + "Xem USB còn cắm không và file có đang mở ở chương trình khác không, rồi chọn lại.", zipPath, error);
        }
    }

    /// <summary>Replaces all shop data. Returns where the data before it was kept.</summary>
    public string Restore(string zipPath)
    {
        using (folder.Lock())
        {
            var work = Path.Combine(folder.Root, $"khoi-phuc-{Guid.NewGuid():N}");
            var (incoming, outgoing) = (Path.Combine(work, "moi"), Path.Combine(work, "cu"));
            try
            {
                Open(zipPath, (archive, manifest) => Extract(archive, manifest, incoming));
                var safety = Path.Combine(folder.SafetyBackups,
                    $"truoc-khoi-phuc-{folder.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}.zip");
                Pack(safety);
                GoOnCounting(incoming);
                Swap(incoming, outgoing);
                return safety;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                throw new ShopDataException(DataFault.Blocked,
                    "Không khôi phục được vì một file dữ liệu đang mở hoặc ổ đĩa đầy. Dữ liệu cũ vẫn nguyên. "
                    + "Đóng các cửa sổ khác rồi thử lại.", zipPath, error);
            }
            finally
            {
                TryDeleteFolder(work);
            }
        }
    }

    /// <summary>
    /// Papers and labels given out since the backup carry numbers that must not be given out a second time, so the
    /// counters never go back with the data.
    /// </summary>
    private void GoOnCounting(string incoming)
    {
        OrderStore.KeepCounting(folder.Orders, Path.Combine(incoming, ShopFolder.OrdersName));
        OffcutStore.KeepCounting(folder.OffcutFile, Path.Combine(incoming, Path.GetFileName(folder.OffcutFile)));
    }

    private BackupInfo Pack(string zipPath)
    {
        var files = DataFiles().ToList();
        var manifest = new Manifest(NewestVersion, folder.Now, []);
        AtomicFile.Write(zipPath, stream =>
        {
            using var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
            manifest = manifest with { Files = files.Select(name => Add(archive, name)).ToList() };
            using var entry = archive.CreateEntry(ManifestName).Open();
            JsonSerializer.Serialize(entry, manifest, ShopJson.Options);
        }, keepBackup: false);
        return InfoOf(manifest);
    }

    private PackedFile Add(ZipArchive archive, string name)
    {
        var bytes = File.ReadAllBytes(Path.Combine(folder.Root, name));
        // Photos are packed already; trying again would only take time.
        var packing = PhotoStore.IsPhoto(Path.GetFileName(name))
            ? CompressionLevel.NoCompression : CompressionLevel.Optimal;
        using var entry = archive.CreateEntry(name, packing).Open();
        entry.Write(bytes);
        return new PackedFile(name, bytes.Length, HashOf(bytes));
    }

    /// <summary>Names with forward slashes, relative to the shop folder. Damaged files go along too.</summary>
    private IEnumerable<string> DataFiles() => Directory
        .EnumerateFiles(folder.Root, "*", SearchOption.AllDirectories)
        .Select(path => Path.GetRelativePath(folder.Root, path).Replace('\\', '/'))
        .Where(IsData)
        .Order(StringComparer.Ordinal);

    /// <summary>Also keeps a crafted backup from writing outside the shop folder.</summary>
    private static bool IsData(string name) => name.IndexOfAny(['\\', ':']) < 0 && name.Split('/') switch
    {
        [var file] => file is "bang-gia.json" or "xuong.json" or "tam-thua.json" or "may-cat.json"
            || Path.GetFileNameWithoutExtension(file) == ShopProfileStore.LogoName,
        [var place, var file] => place == ShopFolder.OrdersName && IsOrderData(file),
        [var place, OrderStore.RemovedName, var file] => place == ShopFolder.OrdersName && IsOrderData(file),
        [var place, PhotoStore.PlaceName, var file] => place == ShopFolder.OrdersName && PhotoStore.IsPhoto(file),
        _ => false,
    };

    private static bool IsOrderData(string file) => file != OrderStore.IndexName
        && (file.EndsWith(".json", StringComparison.Ordinal)
            || file.Contains(ShopFolder.AsideMark, StringComparison.Ordinal));

    private T Open<T>(string zipPath, Func<ZipArchive, Manifest, T> use)
    {
        try
        {
            using var stream = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            var manifest = ReadManifest(archive, zipPath);
            foreach (var file in manifest.Files)
                ReadChecked(archive, file, zipPath);
            return use(archive, manifest);
        }
        catch (Exception error) when (error is InvalidDataException or JsonException or NullReferenceException
            or KeyNotFoundException or InvalidOperationException)
        {
            throw NotOurs(zipPath, error);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new ShopDataException(DataFault.Missing, $"Không thấy file sao lưu {zipPath}.", zipPath, error);
        }
    }

    private static Manifest ReadManifest(ZipArchive archive, string zipPath)
    {
        var entry = archive.GetEntry(ManifestName) ?? throw NotOurs(zipPath, null);
        using var stream = entry.Open();
        using var document = JsonDocument.Parse(stream);
        if (document.RootElement.GetProperty(nameof(Manifest.Version)).GetInt32() > NewestVersion)
        {
            throw new ShopDataException(DataFault.Newer,
                "File sao lưu này do bản VietnamNest mới hơn tạo. Cập nhật app rồi khôi phục lại.", zipPath);
        }
        var manifest = document.Deserialize<Manifest>(ShopJson.Options) ?? throw NotOurs(zipPath, null);
        var isSound = manifest.Files.All(file => IsData(file.Name) && file.Length >= 0)
            && manifest.Files.Sum(file => file.Length) <= LargestBytes;
        return isSound ? manifest : throw NotOurs(zipPath, null);
    }

    private static byte[] ReadChecked(ZipArchive archive, PackedFile file, string zipPath)
    {
        var entry = archive.GetEntry(file.Name);
        if (entry is null || entry.Length != file.Length)
            throw NotOurs(zipPath, null);
        var bytes = new byte[file.Length];
        using var stream = entry.Open();
        var read = stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
        return read == bytes.Length && HashOf(bytes) == file.Sha256 ? bytes : throw NotOurs(zipPath, null);
    }

    private static bool Extract(ZipArchive archive, Manifest manifest, string target)
    {
        Directory.CreateDirectory(Path.Combine(target, ShopFolder.OrdersName));
        foreach (var file in manifest.Files)
        {
            var path = Path.Combine(target, file.Name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, ReadChecked(archive, file, target));
        }
        return true;
    }

    /// <summary>Moves the old data out and the new data in, and puts the old back when any step fails.</summary>
    private void Swap(string incoming, string outgoing)
    {
        Directory.CreateDirectory(outgoing);
        var moved = new Stack<(string From, string To)>();
        try
        {
            var current = Directory.EnumerateFiles(folder.Root).Where(IsTopLevelData).Append(folder.Orders).ToList();
            foreach (var old in current)
                MoveNoted(old, Path.Combine(outgoing, Path.GetFileName(old)));
            foreach (var file in Directory.EnumerateFileSystemEntries(incoming).ToList())
                MoveNoted(file, Path.Combine(folder.Root, Path.GetFileName(file)));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            while (moved.TryPop(out var step))
                Move(step.To, step.From);
            throw;
        }

        void MoveNoted(string from, string to)
        {
            Move(from, to);
            moved.Push((from, to));
        }
    }

    /// <summary>A data file, or the previous version kept beside it.</summary>
    private static bool IsTopLevelData(string path)
    {
        var name = Path.GetFileName(path);
        return IsData(name) || (name.EndsWith(AtomicFile.BackupExtension, StringComparison.Ordinal)
            && IsData(name[..^AtomicFile.BackupExtension.Length]));
    }

    private static void Move(string from, string to)
    {
        if (Directory.Exists(from))
            Directory.Move(from, to);
        else
            File.Move(from, to);
    }

    private static void TryDeleteFolder(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Left behind, it is only disk space: nothing reads it.
        }
    }

    private static BackupInfo InfoOf(Manifest manifest) => new(manifest.CreatedAt,
        manifest.Files.Count(file => file.Name.StartsWith($"{ShopFolder.OrdersName}/BG-", StringComparison.Ordinal)
            && file.Name.EndsWith(".json", StringComparison.Ordinal)),
        manifest.Files.Count);

    private static string HashOf(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private static ShopDataException NotOurs(string zipPath, Exception? cause) => new(DataFault.Damaged,
        "File này không phải bản sao lưu của VietnamNest, hoặc đã hỏng. "
        + "Dữ liệu đang có không thay đổi. Chọn file khác.",
        zipPath, cause);

    private sealed record Manifest(int Version, DateTime CreatedAt, IReadOnlyList<PackedFile> Files);

    private sealed record PackedFile(string Name, long Length, string Sha256);
}
