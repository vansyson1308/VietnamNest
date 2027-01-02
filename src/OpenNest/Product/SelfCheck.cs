#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using VietnamNest.Shop.Documents;
using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Storage;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product;

/// <summary>
/// Makes one small sign from typing to cut files without a window, in a folder of its own, to show that
/// an installed copy works on this computer. <c>VietnamNest.exe --tu-kiem C:\thu</c> writes the files and
/// ket-qua.txt there; the exit code is 0 when everything worked. The installer build runs it, and someone
/// helping a shop can too.
/// </summary>
internal static class SelfCheck
{
    internal const string Switch = "--tu-kiem";
    internal const string ReportName = "ket-qua.txt";

    private const string Lettering = "CÀ PHÊ AN";
    private const string Construction = "mica-sang-formex";

    /// <summary>The folder after the switch, or null when the app was started the usual way.</summary>
    internal static string? FolderIn(IReadOnlyList<string> arguments)
    {
        var at = arguments.ToList().FindIndex(argument =>
            argument.Equals(Switch, StringComparison.OrdinalIgnoreCase));
        return at >= 0 && at + 1 < arguments.Count ? arguments[at + 1] : null;
    }

    /// <summary>Returns the exit code. Every step done is in the report, and after a failure the error.</summary>
    internal static int Run(string folder)
    {
        Directory.CreateDirectory(folder);
        var steps = new List<string> { $"{ProductInfo.Name} {ProductInfo.Version}", Application() };
        var succeeded = false;
        try
        {
            MakeSign(folder, steps);
            succeeded = true;
            steps.Add("TỐT");
        }
        catch (Exception error)
        {
            steps.Add($"HỎNG: {error}");
        }
        File.WriteAllLines(Path.Combine(folder, ReportName), steps);
        return succeeded ? 0 : 1;
    }

    private static void MakeSign(string folder, List<string> steps)
    {
        var clock = Stopwatch.StartNew();
        var session = new ShopSession(new ShopFolder(Path.Combine(folder, "du-lieu")), new InstalledFonts());
        var customer = new Customer { Name = "Khách thử" };
        var sign = Sign(session.Fonts);
        Done($"Phông chữ: {sign.Lines[0].Font?.Family}");

        var draft = session.DraftSign(sign, customer);
        Done($"Dựng chữ: {draft.Build.Artwork.Glyphs.Count} chữ");

        var layout = session.LayOutAsync([sign], null, customer,
            new LayoutOptions { TimePerMaterial = TimeSpan.FromSeconds(5) }, null, CancellationToken.None)
            .GetAwaiter().GetResult();
        Require(layout.Plans.Count > 0 && layout.Plans.All(plan => plan.Unplaced.Count == 0), "Chưa xếp hết chi tiết.");
        Done($"Xếp tấm: {layout.Plans.Sum(plan => plan.Sheets.Count)} tấm");

        var quote = session.QuoteFor(layout, [], []);
        Require(quote.TotalVnd > 0, "Báo giá bằng 0.");
        var order = session.Orders.Create(new Order
        {
            Id = "",
            Number = "",
            Customer = customer,
            Signs = [sign],
            Quote = quote,
            CutPlans = layout.Plans,
        });
        Require(session.Orders.Load(order.Number).Quote.TotalVnd == quote.TotalVnd, "Đơn đọc lại khác lúc lưu.");
        Done($"Lưu đơn {order.Number}: {quote.TotalVnd:0} đ");

        var quotePaper = Path.Combine(folder, "bao-gia.pdf");
        ShopDocuments.WriteQuote(order, new ShopProfile { Name = "Xưởng thử" }, [draft.Build], quotePaper);
        Done($"In báo giá: {new FileInfo(quotePaper).Length / 1024} KB");

        var export = session.ExportCutting(layout, session.DefaultMachines(layout, order.Number),
            Path.Combine(folder, "file-cat"), overwrite: true);
        Require(export.Succeeded, string.Join(" ", export.Notices.Select(notice => notice.Text)));
        Done($"Xuất file cắt: {export.Files.Count} file");

        void Done(string step) => steps.Add($"{clock.ElapsedMilliseconds,6} ms  {step}");
    }

    private static SignSpec Sign(InstalledFonts fonts)
    {
        var font = fonts.List().Where(face => face.Vietnamese == VietnameseSupport.FullUnicode && !face.IsItalic)
            .OrderBy(face => face.Family is "Arial" ? 0 : 1).ThenByDescending(face => face.Weight).FirstOrDefault()
            ?? throw new InvalidOperationException("Máy này không có phông chữ nào đủ dấu tiếng Việt.");
        return new SignSpec
        {
            Construction = SignConstructions.Defaults().First(kind => kind.Id == Construction),
            Lines = [new SignLine { Text = Lettering, CapHeightMm = 300, Font = font.ToChoice() }],
        };
    }

    private static void Require(bool holds, string otherwise)
    {
        if (!holds)
            throw new InvalidOperationException(otherwise);
    }

    private static string Application() =>
        $"{AppContext.BaseDirectory} | {Environment.OSVersion} | .NET {Environment.Version}";
}
