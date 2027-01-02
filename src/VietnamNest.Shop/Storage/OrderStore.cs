using System.Globalization;
using System.Text.RegularExpressions;
using VietnamNest.Shop.Orders;

namespace VietnamNest.Shop.Storage;

/// <summary>Orders, one readable file each, so one broken file never takes the others with it.</summary>
public sealed partial class OrderStore
{
    internal const string IndexName = "chi-muc.json";
    internal const string CounterName = "so-don.json";
    internal const string RemovedName = "da-xoa";

    private const int NewestVersion = 1;
    private const string Extension = ".json";

    private readonly ShopFolder folder;
    private readonly OrderIndex index;

    public OrderStore(ShopFolder folder)
    {
        this.folder = folder;
        index = new OrderIndex(Path.Combine(folder.Orders, IndexName));
    }

    private string Removed => Path.Combine(folder.Orders, RemovedName);

    /// <summary>Saves a new order under the next free number. Its id, number and times are filled in here.</summary>
    public Order Create(Order order)
    {
        using (folder.Lock())
        {
            var now = folder.Now;
            var created = order with
            {
                Version = NewestVersion,
                Id = Guid.NewGuid().ToString("N"),
                Number = TakeNumber(now),
                CreatedAt = now,
                ChangedAt = now,
            };
            ShopJson.Write(PathOf(created.Number), created);
            return created;
        }
    }

    /// <summary>
    /// Saves changes and returns the order as saved: keep that one for the next save. Refuses when
    /// another window saved it since it was opened.
    /// </summary>
    public Order Save(Order order)
    {
        using (folder.Lock())
        {
            var current = Load(order.Number);
            if (current.Id != order.Id || current.ChangedAt != order.ChangedAt)
            {
                throw new ShopDataException(DataFault.Conflict,
                    $"Đơn {order.Number} vừa được sửa ở cửa sổ khác. Mở lại đơn rồi sửa tiếp.",
                    PathOf(order.Number));
            }
            var now = folder.Now;
            var saved = order with
            {
                Version = NewestVersion,
                CreatedAt = current.CreatedAt,
                ChangedAt = now > current.ChangedAt ? now : current.ChangedAt.AddTicks(1),
            };
            ShopJson.Write(PathOf(order.Number), saved);
            return saved;
        }
    }

    /// <summary>
    /// Puts back an order exactly as it was before <paramref name="saved"/>, unless someone changed it since. Whoever
    /// holds <paramref name="before"/> can then go on with it.
    /// </summary>
    internal void TakeBack(Order saved, Order before)
    {
        using (folder.Lock())
        {
            if (Load(saved.Number).ChangedAt == saved.ChangedAt)
                ShopJson.Write(PathOf(before.Number), before);
        }
    }

    public Order Load(string number) => Read(PathOf(number));

    /// <summary>Goes back to the version before a broken file. The broken file stays, under another name.</summary>
    public Order RecoverPrevious(string number)
    {
        using (folder.Lock())
        {
            var path = PathOf(number);
            var previous = Read(path + AtomicFile.BackupExtension);
            if (File.Exists(path))
                folder.SetAside(path);
            ShopJson.Write(path, previous);
            return previous;
        }
    }

    /// <summary>Takes an order off the list. Its file is kept and its number is never used again.</summary>
    public void Remove(string number) => Move(PathOf(number), Path.Combine(Removed, number + Extension), number);

    public void BringBack(string number) => Move(Path.Combine(Removed, number + Extension), PathOf(number), number);

    /// <summary>Orders taken off the list, newest first. They are few, so their files are read each time.</summary>
    public OrderList FindRemoved(OrderQuery query)
    {
        var problems = new List<DataProblem>();
        if (!Directory.Exists(Removed))
            return new OrderList([], problems);
        var orders = new DirectoryInfo(Removed).EnumerateFiles("*" + Extension)
            .Where(file => NumberPattern().IsMatch(Path.GetFileNameWithoutExtension(file.Name)))
            .Select(file => Summarize(file, problems)).OfType<OrderSummary>().Where(query.Matches)
            .OrderByDescending(order => order.CreatedAt)
            .ThenByDescending(order => order.Number, StringComparer.Ordinal).ToList();
        return new OrderList(orders, problems);
    }

    public OrderList List() => Find(new OrderQuery());

    public OrderList Find(OrderQuery query)
    {
        var found = new List<(FileInfo File, OrderSummary Summary)>();
        var problems = new List<DataProblem>();
        var isIndexed = true;
        foreach (var file in new DirectoryInfo(folder.Orders).EnumerateFiles("*" + Extension))
        {
            if (!NumberPattern().IsMatch(Path.GetFileNameWithoutExtension(file.Name)))
                continue;
            if (index.Find(file) is { } known)
            {
                found.Add((file, known));
                continue;
            }
            isIndexed = false;
            if (Summarize(file, problems) is { } summary)
                found.Add((file, summary));
        }
        if (!isIndexed)
            index.Replace(found);
        var orders = found.Select(item => item.Summary).Where(query.Matches)
            .OrderByDescending(order => order.CreatedAt)
            .ThenByDescending(order => order.Number, StringComparer.Ordinal);
        return new OrderList(orders.ToList(), problems);
    }

    private static OrderSummary? Summarize(FileInfo file, List<DataProblem> problems)
    {
        try
        {
            return OrderSummary.Of(Read(file.FullName));
        }
        catch (ShopDataException error)
        {
            problems.Add(new DataProblem(error.Fault, file.FullName, error.Message));
        }
        catch (Exception error) when (error is NullReferenceException or ArgumentException or OverflowException)
        {
            problems.Add(new DataProblem(DataFault.Damaged, file.FullName,
                $"File {file.Name} bị hỏng, không đọc được. File vẫn để nguyên tại {file.FullName}."));
        }
        return null;
    }

    /// <summary>Counts up within the month. Written first, so a crash skips a number and never repeats one.</summary>
    private string TakeNumber(DateTime now)
    {
        var month = now.ToString("yyMM", CultureInfo.InvariantCulture);
        var path = Path.Combine(folder.Orders, CounterName);
        var counters = ReadCounters(path);
        var next = Math.Max(counters.Last.GetValueOrDefault(month), HighestOnDisk(month)) + 1;
        ShopJson.Write(path, new Counters(new Dictionary<string, int>(counters.Last) { [month] = next }));
        return $"BG-{month}-{next:000}";
    }

    /// <summary>Carries the numbers given out over to a folder of orders that is about to replace this one.</summary>
    internal static void KeepCounting(string current, string replacement)
    {
        var merged = new Dictionary<string, int>(ReadCounters(Path.Combine(replacement, CounterName)).Last);
        foreach (var (month, last) in ReadCounters(Path.Combine(current, CounterName)).Last)
            merged[month] = Math.Max(last, merged.GetValueOrDefault(month));
        if (merged.Count > 0)
            ShopJson.Write(Path.Combine(replacement, CounterName), new Counters(merged), keepBackup: false);
    }

    private static Counters ReadCounters(string path)
    {
        try
        {
            return ShopJson.Read<Counters>(path, _ => 0, 0);
        }
        catch (ShopDataException error) when (error.Fault is DataFault.Missing or DataFault.Damaged)
        {
            return new Counters([]);
        }
    }

    private int HighestOnDisk(string month)
    {
        string[] places = Directory.Exists(Removed) ? [folder.Orders, Removed] : [folder.Orders];
        return places.SelectMany(place => Directory.EnumerateFiles(place, $"BG-{month}-*"))
            .Select(path => NumberPattern().Match(Path.GetFileName(path).Split('.')[0]))
            .Where(match => match.Success)
            .Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))
            .DefaultIfEmpty(0).Max();
    }

    private void Move(string from, string to, string number)
    {
        using (folder.Lock())
        {
            if (!File.Exists(from))
                throw new ShopDataException(DataFault.Missing, $"Không thấy đơn {number}.", from);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Move(from, to);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                throw new ShopDataException(DataFault.Blocked,
                    $"Không chuyển được đơn {number}. File đang bị chương trình khác giữ, thử lại sau.", from, error);
            }
        }
    }

    private string PathOf(string number) => NumberPattern().IsMatch(number)
        ? Path.Combine(folder.Orders, number + Extension)
        : throw new ShopDataException(DataFault.Missing, $"Số đơn {number} không đúng dạng BG-2701-003.");

    private static Order Read(string path) => ShopJson.Read<Order>(path, order => order.Version, NewestVersion);

    [GeneratedRegex(@"^BG-\d{4}-(\d{3,6})$", RegexOptions.CultureInvariant)]
    private static partial Regex NumberPattern();

    private sealed record Counters(Dictionary<string, int> Last);
}
