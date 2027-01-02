namespace VietnamNest.Shop.Storage;

/// <summary>Shop data as read, with what went wrong when it is not the file's own content.</summary>
public sealed record Loaded<T>(T Value, DataProblem? Problem);

/// <summary>One data file with its previous version beside it. Broken files are kept, never written over.</summary>
internal sealed class JsonStore<T>(ShopFolder folder, string path, Func<T> initial, Func<T, int> versionOf,
    int newestVersion) where T : class
{
    /// <summary>The file, else the version before it, else a fresh start; never throws for a broken file.</summary>
    public Loaded<T> Load()
    {
        try
        {
            return new Loaded<T>(Read(path), null);
        }
        catch (ShopDataException error) when (error.Fault == DataFault.Missing)
        {
            return new Loaded<T>(initial(), null);
        }
        catch (ShopDataException error)
        {
            return ReadBackup() is { } backup
                ? new Loaded<T>(backup, ProblemOf(error, " Đang dùng bản lưu ngay trước đó."))
                : new Loaded<T>(initial(), ProblemOf(error, " Đang dùng dữ liệu ban đầu."));
        }
    }

    public void Save(T value)
    {
        using (folder.Lock())
        {
            ClearTheWay();
            ShopJson.Write(path, value);
        }
    }

    /// <summary>Reads, changes and saves as one step, so another window's change is never lost.</summary>
    public TResult Change<TResult>(Func<T, (T Value, TResult Result)> change)
    {
        using (folder.Lock())
        {
            var (value, result) = change(ReadForChange());
            ClearTheWay();
            ShopJson.Write(path, value);
            return result;
        }
    }

    private T ReadForChange()
    {
        try
        {
            return Read(path);
        }
        catch (ShopDataException error) when (error.Fault == DataFault.Missing)
        {
            return initial();
        }
        catch (ShopDataException error) when (error.Fault == DataFault.Damaged)
        {
            return ReadBackup() ?? throw new ShopDataException(DataFault.Damaged,
                error.Message + " Khôi phục từ bản sao lưu rồi làm lại.", path, error);
        }
    }

    /// <summary>Sets a broken file aside, and stops before writing over one from a newer version.</summary>
    private void ClearTheWay()
    {
        try
        {
            Read(path);
        }
        catch (ShopDataException error) when (error.Fault == DataFault.Missing)
        {
        }
        catch (ShopDataException error) when (error.Fault == DataFault.Damaged)
        {
            folder.SetAside(path);
        }
    }

    private T Read(string file) => ShopJson.Read(file, versionOf, newestVersion);

    private T? ReadBackup()
    {
        try
        {
            return Read(path + AtomicFile.BackupExtension);
        }
        catch (ShopDataException)
        {
            return null;
        }
    }

    private DataProblem ProblemOf(ShopDataException error, string consequence) =>
        new(error.Fault, path, error.Message + consequence);
}
