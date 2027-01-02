using System.Security.Cryptography;
using System.Text;
using VietnamNest.Shop.Licensing;

namespace VietnamNest.KeyMaker;

/// <summary>
/// The seller's folder: the private key locked with a password, the public key the installer carries,
/// and a list of every key given out, which opens in Excel.
/// </summary>
internal sealed class KeyFolder(string root)
{
    private const int PasswordRounds = 600_000;
    private const string ListHeader = "Ngày cấp,Tên xưởng,Số máy,Mã máy,Khoá";

    public string Root { get; } = Path.GetFullPath(root);
    public string PrivateFile => Path.Combine(Root, "khoa-rieng.pem");
    public string PublicFile => Path.Combine(Root, "khoa-cong-khai.txt");
    public string ListFile => Path.Combine(Root, "khoa-da-cap.csv");

    public bool HasKeys => File.Exists(PrivateFile);

    /// <summary>Makes the one pair of keys. Refuses to replace one: every key sold would stop working.</summary>
    public string MakePair(string password)
    {
        if (HasKeys)
            throw new LicenseException($"Đã có khoá ở {PrivateFile}. Tạo lại thì mọi khoá đã bán sẽ hỏng, nên dừng.");
        Directory.CreateDirectory(Root);
        using var pair = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var locked = new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, PasswordRounds);
        File.WriteAllText(PrivateFile, pair.ExportEncryptedPkcs8PrivateKeyPem(password, locked));
        var publicKey = Convert.ToBase64String(pair.ExportSubjectPublicKeyInfo());
        File.WriteAllText(PublicFile, publicKey);
        return publicKey;
    }

    /// <summary>Signs a key, checks it the way the app will, and adds it to the list.</summary>
    public string Issue(LicenseKey key, string password)
    {
        using var pair = ECDsa.Create();
        try
        {
            pair.ImportFromEncryptedPem(File.ReadAllText(PrivateFile), password);
        }
        catch (Exception error) when (error is CryptographicException or ArgumentException)
        {
            throw new LicenseException("Sai mật khẩu, hoặc file khoa-rieng.pem đã hỏng.");
        }
        var text = key.Sign(pair);
        Check(text);
        AddToList(key, text);
        return text;
    }

    public LicenseKey Check(string text)
    {
        using var publicKey = ECDsa.Create();
        publicKey.ImportSubjectPublicKeyInfo(Convert.FromBase64String(File.ReadAllText(PublicFile).Trim()), out _);
        return LicenseKey.Read(text, publicKey);
    }

    private void AddToList(LicenseKey key, string text)
    {
        // Excel reads UTF-8 only with the mark at the front, which a new file gets here.
        if (!File.Exists(ListFile))
            File.WriteAllText(ListFile, ListHeader + Environment.NewLine, new UTF8Encoding(true));
        string[] cells =
        [
            $"{key.IssuedOn:yyyy-MM-dd}", key.ShopName, $"{key.Seats}", string.Join(" ", key.Computers), text,
        ];
        File.AppendAllText(ListFile, string.Join(",", cells.Select(Quoted)) + Environment.NewLine);
    }

    private static string Quoted(string cell) => $"\"{cell.Replace("\"", "\"\"")}\"";
}
