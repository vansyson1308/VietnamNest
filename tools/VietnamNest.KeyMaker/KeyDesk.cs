using System.Text;
using VietnamNest.Shop.Licensing;

namespace VietnamNest.KeyMaker;

/// <summary>Asks the seller for what a key needs, one question at a time.</summary>
internal sealed class KeyDesk(KeyFolder folder)
{
    private const int ShortestPassword = 8;

    public int Run()
    {
        if (!folder.HasKeys)
            return MakePair();
        Console.WriteLine("1. Cấp khoá cho một xưởng\n2. Xem một khoá ghi gì");
        return Ask("Chọn 1 hoặc 2") == "2" ? Show() : Issue();
    }

    private int MakePair()
    {
        Console.WriteLine("Chưa có cặp khoá. Tạo bây giờ, chỉ làm một lần cho cả sản phẩm.");
        Console.WriteLine("Đặt mật khẩu để khoá file. Quên mật khẩu là không cấp thêm khoá được nữa.");
        var password = AskHidden("Mật khẩu");
        if (password.Length < ShortestPassword)
            throw new LicenseException($"Mật khẩu cần ít nhất {ShortestPassword} ký tự.");
        if (AskHidden("Nhập lại mật khẩu") != password)
            throw new LicenseException("Hai lần nhập không giống nhau.");
        var publicKey = folder.MakePair(password);
        Console.WriteLine($"""

            Xong. Hai file trong {folder.Root}:
              khoa-rieng.pem      GIỮ KÍN, chép thêm một bản ra USB. Ai có file này và mật khẩu đều cấp được khoá.
              khoa-cong-khai.txt  đưa vào lúc đóng bộ cài, không cần giấu:

            {publicKey}
            """);
        return 0;
    }

    private int Issue()
    {
        var key = new LicenseKey
        {
            ShopName = Ask("Tên xưởng (in trong app)"),
            Seats = AskCount("Số máy được dùng"),
            Computers = AskComputers(),
            IssuedOn = DateOnly.FromDateTime(DateTime.Now),
        };
        var text = folder.Issue(key, AskHidden("Mật khẩu"));
        Console.WriteLine($"\nKhoá của {key.ShopName}, gửi cả dòng cho xưởng:\n\n{text}\n\nĐã ghi vào {folder.ListFile}");
        return 0;
    }

    private int Show()
    {
        var key = folder.Check(Ask("Dán khoá"));
        var computers = key.Computers.Count == 0 ? "máy nào cũng dùng được" : string.Join(", ", key.Computers);
        Console.WriteLine($"\nKhoá đúng. {key.ShopName}, {key.Seats} máy ({computers}), cấp ngày {key.IssuedOn:dd\\/MM\\/yyyy}.");
        return 0;
    }

    private static string[] AskComputers()
    {
        Console.WriteLine("Mã máy: xưởng mở Giới thiệu trong app rồi gửi. Nhiều máy thì cách nhau bằng dấu phẩy.");
        Console.WriteLine("Để trống thì khoá chạy trên mọi máy, xưởng đưa cho người khác vẫn dùng được.");
        return Ask("Mã máy").Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries)
            .Select(code => ComputerCode.Normalize(code)
                ?? throw new LicenseException($"Mã máy {code} không đúng. Mã có 8 chữ, dạng 7K2M-9QXA."))
            .ToArray();
    }

    private static int AskCount(string question) =>
        int.TryParse(Ask(question), out var count) ? count : throw new LicenseException("Số máy phải là một số.");

    private static string Ask(string question)
    {
        Console.Write($"{question}: ");
        return Console.ReadLine()?.Trim() ?? "";
    }

    private static string AskHidden(string question)
    {
        if (Console.IsInputRedirected)
            return Ask(question);
        Console.Write($"{question}: ");
        var typed = new StringBuilder();
        while (Console.ReadKey(intercept: true) is { Key: not ConsoleKey.Enter } key)
        {
            if (key.Key == ConsoleKey.Backspace)
                typed.Length = Math.Max(0, typed.Length - 1);
            else if (!char.IsControl(key.KeyChar))
                typed.Append(key.KeyChar);
        }
        Console.WriteLine();
        return typed.ToString();
    }
}
