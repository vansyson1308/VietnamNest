using System.Diagnostics;

namespace VietnamNest.Shop.Storage;

/// <summary>Lets one window at a time change the shop folder. Held by an open file, so a crash frees it.</summary>
internal sealed class FileLock : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    private readonly FileStream stream;

    private FileLock(FileStream stream) => this.stream = stream;

    public static FileLock Take(string path)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                return new FileLock(File.Open(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
            }
            catch (IOException error)
                when (error is not DirectoryNotFoundException && waited.Elapsed < Patience)
            {
                Thread.Sleep(10);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                throw new ShopDataException(DataFault.Blocked,
                    "Dữ liệu xưởng đang được cửa sổ khác dùng, hoặc thư mục không cho ghi. "
                    + "Đóng cửa sổ kia rồi thử lại.",
                    path, error);
            }
        }
    }

    public void Dispose() => stream.Dispose();
}
