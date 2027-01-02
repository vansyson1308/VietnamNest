using System.Security.Cryptography;
using VietnamNest.Shop.Storage;

namespace VietnamNest.Shop.Licensing;

/// <summary>
/// Trial and license of this computer, worked out from one small file and the clock. Nothing is sent or
/// asked anywhere. It keeps an honest shop informed; it does not try to beat someone who edits the file.
/// </summary>
public sealed class LicenseService
{
    public const int TrialDays = 30;
    internal const string FileName = "ban-quyen.json";

    private readonly string path;
    private readonly string? publicKey;
    private readonly TimeProvider clock;
    private readonly object gate = new();
    private State state;
    private bool mayWrite = true;

    /// <param name="folder">Where the file is kept: the app's own settings folder.</param>
    /// <param name="publicKey">
    /// The seller's public key as base64 (SubjectPublicKeyInfo). Blank makes this a test copy without limits.
    /// </param>
    /// <param name="computer">This computer's code; read from Windows when null.</param>
    public LicenseService(string folder, string? publicKey, TimeProvider? clock = null, string? computer = null)
    {
        path = Path.Combine(folder, FileName);
        this.publicKey = string.IsNullOrWhiteSpace(publicKey) ? null : publicKey.Trim();
        this.clock = clock ?? TimeProvider.System;
        Computer = computer ?? ComputerCode.Current();
        state = this.publicKey is null ? new State() : Load();
    }

    /// <summary>The code the shop sends the seller, "7K2M-9QXA".</summary>
    public string Computer { get; }

    public LicenseStatus Status
    {
        get
        {
            lock (gate)
                return publicKey is null ? TestCopy() : StatusNow();
        }
    }

    /// <summary>Checks a pasted key and, when it holds for this computer, keeps it.</summary>
    /// <exception cref="LicenseException">The key cannot be used here; the message says why.</exception>
    public LicenseStatus Enter(string text)
    {
        if (publicKey is null)
            throw new LicenseException("Bản thử nghiệm này không cần khoá bản quyền.");
        var key = Read(text);
        if (!key.Covers(Computer))
            throw new LicenseException(OtherComputerText());
        lock (gate)
        {
            mayWrite = true;
            Save(state with { Key = text.Trim() });
            return StatusNow();
        }
    }

    /// <summary>Null when the action is allowed, else one Vietnamese message to show.</summary>
    public string? WhyBlocked(LicensedAction action)
    {
        if (Status.Kind != LicenseKind.TrialOver)
            return null;
        var stopped = action == LicensedAction.CreateOrder ? "tạo đơn mới" : "xuất file cắt";
        return $"Hết {TrialDays} ngày dùng thử nên chưa {stopped} được. Nhập khoá bản quyền để làm tiếp. "
            + "Đơn cũ vẫn mở, in và sao lưu bình thường.";
    }

    private static LicenseStatus TestCopy() => new(LicenseKind.TestCopy,
        "Bản thử nghiệm: dùng đủ chức năng, không giới hạn ngày, chưa phải bản bán.");

    private LicenseStatus StatusNow()
    {
        if (KeptKey() is { } key && key.Covers(Computer))
        {
            return new LicenseStatus(LicenseKind.Licensed,
                $"Đã có bản quyền: {key.ShopName}, {key.Seats} máy, cấp ngày {key.IssuedOn:dd\\/MM\\/yyyy}.", 0, key);
        }
        var left = DaysLeft();
        var problem = state.Key is null ? "" : OtherComputerText() + " ";
        return left > 0
            ? new LicenseStatus(LicenseKind.Trial, $"{problem}Dùng thử đủ chức năng, còn {left} ngày.", left)
            : new LicenseStatus(LicenseKind.TrialOver,
                $"{problem}Đã hết {TrialDays} ngày dùng thử. Đơn cũ vẫn mở, in và sao lưu được. "
                + "Nhập khoá bản quyền để tạo đơn mới và xuất file cắt.");
    }

    private string OtherComputerText() =>
        $"Khoá này cấp cho máy khác. Gửi mã máy {Computer} cho nơi bán để lấy khoá cho máy này.";

    private LicenseKey? KeptKey()
    {
        try
        {
            return state.Key is { } text ? Read(text) : null;
        }
        catch (LicenseException)
        {
            return null;
        }
    }

    private LicenseKey Read(string text)
    {
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey!), out _);
        return LicenseKey.Read(text, key);
    }

    /// <summary>A clock set back counts as standing still, so it never gives days back.</summary>
    private int DaysLeft()
    {
        var today = Today();
        if (today > state.LastDay)
            Save(state with { LastDay = today });
        return Math.Max(0, TrialDays - (state.LastDay.DayNumber - state.FirstDay.DayNumber));
    }

    private State Load()
    {
        var first = new State { FirstDay = Today(), LastDay = Today() };
        try
        {
            return ReadState(path);
        }
        catch (ShopDataException error) when (error.Fault == DataFault.Missing)
        {
            TryWrite(first);
            return first;
        }
        catch (ShopDataException error) when (error.Fault == DataFault.Damaged)
        {
            return ReadBackup(first);
        }
        catch (ShopDataException)
        {
            // Held by another program or written by a newer version: it may hold a key, so leave it be.
            mayWrite = false;
            return first;
        }
    }

    private State ReadBackup(State first)
    {
        try
        {
            return ReadState(path + AtomicFile.BackupExtension);
        }
        catch (ShopDataException)
        {
            return first;
        }
    }

    private static State ReadState(string file) =>
        ShopJson.Read<State>(file, kept => kept.Version, State.NewestVersion);

    private void Save(State changed)
    {
        state = changed;
        TryWrite(changed);
    }

    /// <summary>A disk that refuses must not stop the app: the state then lasts until it closes.</summary>
    private void TryWrite(State changed)
    {
        if (!mayWrite)
            return;
        try
        {
            ShopJson.Write(path, changed);
        }
        catch (ShopDataException)
        {
            // Said again at the next start, when the file is read and found missing.
        }
    }

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    private sealed record State
    {
        public const int NewestVersion = 1;

        public int Version { get; init; } = NewestVersion;
        public DateOnly FirstDay { get; init; }
        public DateOnly LastDay { get; init; }
        public string? Key { get; init; }
    }
}
