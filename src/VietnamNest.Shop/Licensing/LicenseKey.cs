using System.Security.Cryptography;
using System.Text;

namespace VietnamNest.Shop.Licensing;

/// <summary>
/// What a shop bought: its name and the computers that may run the app. A key is this and a signature
/// only the seller can make, so the app checks it without any network.
/// </summary>
public sealed record LicenseKey
{
    /// <summary>The most computers one key can name.</summary>
    public const int MostComputers = 40;

    private const string Mark = "VN1";
    private const byte Layout = 1;
    private const int SignatureLength = 64;
    private const int GroupLength = 5;
    private const int LongestName = 120;

    private static readonly DateOnly FirstDay = new(2026, 1, 1);

    /// <summary>Signed along with the key, so no other signature of the seller's can pass for one.</summary>
    private static readonly byte[] Purpose = "VietnamNest license"u8.ToArray();

    public required string ShopName { get; init; }
    public required DateOnly IssuedOn { get; init; }

    /// <summary>Computers bought. When more than are named in <see cref="Computers"/>, the rest can be added later.</summary>
    public int Seats { get; init; } = 1;

    /// <summary>Codes of the computers the key works on; empty when it works on any.</summary>
    public IReadOnlyList<string> Computers { get; init; } = [];

    /// <summary>Whether the key covers the computer with this code.</summary>
    public bool Covers(string computer) => Computers.Count == 0 || Computers.Contains(computer);

    /// <summary>The key as the seller sends it.</summary>
    public string Sign(ECDsa privateKey)
    {
        var content = Content();
        var signature = privateKey.SignData(Signed(content), HashAlgorithmName.SHA256);
        return $"{Mark}-{CodeText.Write([.. content, .. signature], GroupLength)}";
    }

    /// <summary>Reads a key pasted with any spaces and line breaks, and checks its signature.</summary>
    /// <exception cref="LicenseException">It is not a key, or the seller did not sign it.</exception>
    public static LicenseKey Read(string text, ECDsa publicKey)
    {
        var bytes = BytesOf(text);
        if (bytes is not { Length: > SignatureLength })
            throw Unreadable();
        var content = bytes.AsSpan(0, bytes.Length - SignatureLength);
        var signature = bytes.AsSpan(content.Length);
        if (!publicKey.VerifyData(Signed(content), signature, HashAlgorithmName.SHA256))
            throw Unreadable();
        // The seller signed it, so an unknown layout comes from a newer version, not from a typing slip.
        if (content[0] != Layout)
            throw new LicenseException("Khoá này dành cho bản VietnamNest mới hơn. Cập nhật app rồi nhập lại.");
        return Parse(content);
    }

    private static byte[] Signed(ReadOnlySpan<byte> content) => [.. Purpose, .. content];

    private static byte[]? BytesOf(string text)
    {
        var start = text.IndexOf(Mark, StringComparison.OrdinalIgnoreCase);
        return start < 0 ? null : CodeText.Read(text[(start + Mark.Length)..]);
    }

    private byte[] Content()
    {
        var name = Encoding.UTF8.GetBytes(ShopName.Trim().Normalize());
        if (name.Length is 0 or > LongestName)
            throw new LicenseException("Tên xưởng phải có chữ và không quá dài (khoảng 60 chữ).");
        if (Seats is < 1 or > byte.MaxValue || Computers.Count > MostComputers)
            throw new LicenseException($"Số máy phải từ 1 đến 255, ghi tối đa {MostComputers} mã máy.");
        var day = IssuedOn.DayNumber - FirstDay.DayNumber;
        if (day is < 0 or > ushort.MaxValue)
            throw new LicenseException("Ngày cấp khoá không đúng. Xem lại ngày giờ của máy.");
        var codes = Computers.SelectMany(code => ComputerCode.Read(code)
            ?? throw new LicenseException($"Mã máy {code} không đúng. Mã có 8 chữ, dạng 7K2M-9QXA."));
        return
        [
            Layout, (byte)(day >> 8), (byte)day, (byte)Seats, (byte)Computers.Count, .. codes,
            (byte)name.Length, .. name,
        ];
    }

    private static LicenseKey Parse(ReadOnlySpan<byte> content)
    {
        var computers = new string[content[4]];
        var at = 5;
        for (var i = 0; i < computers.Length; i++, at += ComputerCode.Length)
            computers[i] = ComputerCode.Write(content.Slice(at, ComputerCode.Length));
        return new LicenseKey
        {
            ShopName = Encoding.UTF8.GetString(content.Slice(at + 1, content[at])),
            IssuedOn = FirstDay.AddDays((content[1] << 8) | content[2]),
            Seats = content[3],
            Computers = computers,
        };
    }

    private static LicenseException Unreadable() => new(
        "Khoá không đúng hoặc chép thiếu chữ. Chép lại cả dòng khoá, bắt đầu bằng VN1-, rồi dán vào đây.");
}
