namespace VietnamNest.Shop.Storage;

/// <summary>Replaces files whole: a power cut leaves the old file or the new one, never half of one.</summary>
internal static class AtomicFile
{
    public const string BackupExtension = ".bak";
    private const string TemporaryExtension = ".tmp";
    private const int Attempts = 5;

    /// <summary>Writes the file and, when asked, keeps the one it replaces beside it as ".bak".</summary>
    public static void Write(string path, Action<Stream> write, bool keepBackup = true)
    {
        var temporary = $"{path}.{Guid.NewGuid():N}{TemporaryExtension}";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                write(stream);
                stream.Flush(flushToDisk: true);
            }
            Retry(() => Swap(temporary, path, keepBackup));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new ShopDataException(DataFault.Blocked,
                $"Không ghi được file {Path.GetFileName(path)}. Xem ổ đĩa còn chỗ không và thư mục có cho ghi không.",
                path, error);
        }
        finally
        {
            TryDelete(temporary);
        }
    }

    public static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A leftover temporary file does no harm.
        }
    }

    private static void Swap(string temporary, string path, bool keepBackup)
    {
        if (!File.Exists(path))
            File.Move(temporary, path);
        else if (keepBackup)
            File.Replace(temporary, path, path + BackupExtension, ignoreMetadataErrors: true);
        else
            File.Move(temporary, path, overwrite: true);
    }

    /// <summary>Virus scanners and Explorer hold files for a moment after they change.</summary>
    private static void Retry(Action action)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception error) when (attempt < Attempts && error is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(40 * attempt);
            }
        }
    }
}
