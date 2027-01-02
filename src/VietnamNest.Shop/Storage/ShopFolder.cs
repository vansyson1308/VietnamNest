namespace VietnamNest.Shop.Storage;

/// <summary>
/// The folder that holds all of a shop's data as readable files. Every store that changes it takes
/// the same lock, so two open windows never undo each other's work.
/// </summary>
public sealed class ShopFolder
{
    internal const string OrdersName = "don-hang";

    /// <summary>In the name of every broken file that was set aside.</summary>
    internal const string AsideMark = ".hong-";

    private const string LockName = "khoa";

    private readonly TimeProvider clock;

    public ShopFolder(string root, TimeProvider? clock = null)
    {
        this.clock = clock ?? TimeProvider.System;
        Root = Path.GetFullPath(root);
        try
        {
            Directory.CreateDirectory(Orders);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new ShopDataException(DataFault.Blocked,
                $"Không tạo được thư mục dữ liệu {Root}. Chọn thư mục khác hoặc cho phép ghi vào đó.", Root, error);
        }
    }

    /// <summary>The usual place, in the Windows user's own data.</summary>
    public static ShopFolder Default() =>
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VietnamNest", "xuong"));

    public string Root { get; }
    public string Orders => Path.Combine(Root, OrdersName);
    public string PriceBookFile => Path.Combine(Root, "bang-gia.json");
    public string ProfileFile => Path.Combine(Root, "xuong.json");
    public string MachineFile => Path.Combine(Root, "may-cat.json");
    public string OffcutFile => Path.Combine(Root, "tam-thua.json");

    /// <summary>Copies the app makes by itself before it replaces everything.</summary>
    public string SafetyBackups => Path.Combine(Root, "sao-luu");

    internal DateTime Now => clock.GetLocalNow().DateTime;

    /// <summary>Not reentrant: take it once, at the public method.</summary>
    internal FileLock Lock() => FileLock.Take(Path.Combine(Root, LockName));

    /// <summary>Moves a broken file aside under a new name, where someone can still look at it.</summary>
    internal void SetAside(string path) =>
        File.Move(path, $"{path}{AsideMark}{Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..8]}");
}
