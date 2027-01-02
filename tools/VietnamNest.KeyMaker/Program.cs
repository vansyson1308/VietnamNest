using System.Text;
using VietnamNest.KeyMaker;
using VietnamNest.Shop.Licensing;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;
var folder = new KeyFolder(args.Length > 0
    ? args[0]
    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "VietnamNest-khoa-ban-hang"));
Console.WriteLine($"Cấp khoá bản quyền VietnamNest\nThư mục khoá: {folder.Root}\n");
try
{
    return new KeyDesk(folder).Run();
}
catch (Exception error) when (error is LicenseException or IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"Không làm được: {error.Message}");
    return 1;
}
finally
{
    // Opened by a double click, the window would close before anyone could copy the key.
    if (!Console.IsInputRedirected)
    {
        Console.WriteLine("\nBấm Enter để đóng.");
        Console.ReadLine();
    }
}
