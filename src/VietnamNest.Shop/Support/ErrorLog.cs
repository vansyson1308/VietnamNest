using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace VietnamNest.Shop.Support;

/// <summary>
/// Errors written to text files on this computer, one file a day, for someone the shop chooses to send
/// them to. The app itself sends them nowhere. Writing one never fails loudly.
/// </summary>
public sealed class ErrorLog(string folder, string version, TimeProvider? clock = null)
{
    private const int DaysKept = 30;
    private const long LargestFile = 4 * 1024 * 1024;
    private const string Pattern = "loi-*.txt";

    private readonly TimeProvider clock = clock ?? TimeProvider.System;
    private readonly object gate = new();

    public string Folder { get; } = Path.GetFullPath(folder);

    /// <summary>Adds an error with what the app was doing. Returns the file, or null when it could not be written.</summary>
    public string? Write(Exception error, string doing)
    {
        try
        {
            lock (gate)
            {
                var now = clock.GetLocalNow();
                Directory.CreateDirectory(Folder);
                var file = new FileInfo(Path.Combine(Folder, $"loi-{now:yyyyMMdd}.txt"));
                // An error that repeats with every mouse move would fill the disk.
                if (!file.Exists || file.Length < LargestFile)
                    File.AppendAllText(file.FullName, Entry(error, doing, now), Encoding.UTF8);
                RemoveOldest();
                return file.FullName;
            }
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Adds what went wrong in background work nobody waited for. Work that was told to stop, as nesting is when
    /// the order changes, did not go wrong.
    /// </summary>
    public string? WriteAbandoned(AggregateException error, string doing)
    {
        var faults = error.Flatten().InnerExceptions.Where(inner => inner is not OperationCanceledException).ToList();
        return faults.Count == 0 ? null : Write(new AggregateException(faults), doing);
    }

    private string Entry(Exception error, string doing, DateTimeOffset now) => string.Create(
        CultureInfo.InvariantCulture, $"""
        ==== {now:yyyy-MM-dd HH:mm:ss zzz}
        VietnamNest {version} | {RuntimeInformation.OSDescription} | {RuntimeInformation.FrameworkDescription}
        {CultureInfo.CurrentCulture.Name} | {Environment.WorkingSet / (1024 * 1024)} MB | {Environment.ProcessorCount} CPU
        {doing}
        {error}


        """);

    private void RemoveOldest()
    {
        var old = Directory.GetFiles(Folder, Pattern).OrderDescending(StringComparer.Ordinal).Skip(DaysKept);
        foreach (var path in old)
            File.Delete(path);
    }
}
