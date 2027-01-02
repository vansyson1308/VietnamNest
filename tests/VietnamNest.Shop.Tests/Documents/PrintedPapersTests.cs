using System.Text.RegularExpressions;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Documents;
using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using static VietnamNest.Shop.Tests.Documents.DocumentSamples;

namespace VietnamNest.Shop.Tests.Documents;

public class PrintedPapersTests
{
    private static readonly SignBuild Cafe = Sign(quantity: 2);

    private static IReadOnlyList<PdfProbe> Quote(Order order, params SignBuild[] signs) =>
        Print(file => ShopDocuments.WriteQuote(order, Workshop, signs, file));

    private static IReadOnlyList<PdfProbe> Ticket(Order order, params SignBuild[] signs) =>
        Print(file => ShopDocuments.WriteProductionTicket(order, Workshop, signs, Plans(signs), Prices, file));

    private static Order WithLines(params QuoteLine[] lines) =>
        Order() with { Quote = new Quote { Lines = lines, VatPercent = 10 } };

    private static string TextOf(IEnumerable<PdfProbe> pages) => string.Join('\n', pages.Select(page => page.AllText));

    private static string InOneLine(IEnumerable<PdfProbe> pages) => TextOf(pages).Replace('\n', ' ');

    [Fact]
    public void WriteQuote_PrintsEveryVietnameseLetterInBothWeights()
    {
        var letters = string.Join(' ', VietnameseLetters.All.Chunk(20).Select(chunk => new string(chunk)));
        var shop = Workshop with { Name = letters };
        var order = WithLines(new QuoteLine { Description = letters, UnitPriceVnd = 1000 });
        var pages = Print(file => ShopDocuments.WriteQuote(order, shop, [], file));
        Assert.Equal(134, VietnameseLetters.All.Distinct().Count());
        foreach (var letter in VietnameseLetters.All)
            Assert.True(TextOf(pages).Count(printed => printed == letter) >= 2, $"{letter} is not printed twice");
        Assert.All(pages, page => Assert.Equal(0, page.MissingGlyphs));
    }

    [Fact]
    public void WriteQuote_FortyLongLines_RepeatsTheHeaderAndStaysOnThePaper()
    {
        var name = string.Join(' ', Enumerable.Repeat("Công ty trách nhiệm hữu hạn thương mại dịch vụ", 5));
        var order = WithLines(Enumerable.Range(1, 40).Select(i => new QuoteLine
        {
            Description = $"Hạng mục số {i} làm theo bản vẽ, màu theo mẫu khách chọn, giao và lắp tại công trình",
            Unit = "bộ",
            UnitPriceVnd = 1_000_000 + i,
        }).ToArray()) with
        {
            Customer = new Customer { Name = name, Address = name + new string('x', 200) },
        };
        var pages = Quote(order);
        Assert.True(pages.Count >= 2);
        Assert.Contains(name, InOneLine(pages));
        for (var i = 1; i <= 40; i++)
        {
            var page = Assert.Single(pages, page => page.Texts.Any(text => text.Text == $"1.000.{i:000} đ"));
            Assert.Contains(page.Texts, text => text.Text == "Đơn giá");
        }
        Assert.Contains($"Trang 1/{pages.Count}", pages[0].AllText);
        Assert.All(pages, AssertInsideMargins);
        Assert.All(pages, AssertLinesDoNotCollide);
    }

    /// <summary>A plain picture of 64 by 48 pixels.</summary>
    private static readonly byte[] Jpeg = Convert.FromBase64String(
        "/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDABQODxIPDRQSEBIXFRQYHjIhHhwcHj0sLiQySUBMS0dARkVQWnNiUFVtVkVGZIhl"
        + "bXd7gYKBTmCNl4x9lnN+gXz/2wBDARUXFx4aHjshITt8U0ZTfHx8fHx8fHx8fHx8fHx8fHx8fHx8fHx8fHx8fHx8fHx8fHx8"
        + "fHx8fHx8fHx8fHx8fHz/wAARCAAwAEADASIAAhEBAxEB/8QAHwAAAQUBAQEBAQEAAAAAAAAAAAECAwQFBgcICQoL/8QAtRAA"
        + "AgEDAwIEAwUFBAQAAAF9AQIDAAQRBRIhMUEGE1FhByJxFDKBkaEII0KxwRVS0fAkM2JyggkKFhcYGRolJicoKSo0NTY3ODk6"
        + "Q0RFRkdISUpTVFVWV1hZWmNkZWZnaGlqc3R1dnd4eXqDhIWGh4iJipKTlJWWl5iZmqKjpKWmp6ipqrKztLW2t7i5usLDxMXG"
        + "x8jJytLT1NXW19jZ2uHi4+Tl5ufo6erx8vP09fb3+Pn6/8QAHwEAAwEBAQEBAQEBAQAAAAAAAAECAwQFBgcICQoL/8QAtREA"
        + "AgECBAQDBAcFBAQAAQJ3AAECAxEEBSExBhJBUQdhcRMiMoEIFEKRobHBCSMzUvAVYnLRChYkNOEl8RcYGRomJygpKjU2Nzg5"
        + "OkNERUZHSElKU1RVVldYWVpjZGVmZ2hpanN0dXZ3eHl6goOEhYaHiImKkpOUlZaXmJmaoqOkpaanqKmqsrO0tba3uLm6wsPE"
        + "xcbHyMnK0tPU1dbX2Nna4uPk5ebn6Onq8vP09fb3+Pn6/9oADAMBAAIRAxEAPwCGiiiugxCiiigAooooAKKKKACiiigAoooo"
        + "AKKKKACiiigAooooAKKKKACiiigAooooA//Z");

    [Fact]
    public void WriteQuote_PutsPhotosOnPagesAfterTheSignatures()
    {
        var photos = new[] { new QuotePhoto(Jpeg, "Biển “AN”, ban ngày"), new QuotePhoto(Jpeg, "Biển “AN”, buổi tối") };
        var without = Quote(Order(), Cafe);
        var pages = Print(file => ShopDocuments.WriteQuote(Order(), Workshop, [Cafe], file, photos));
        Assert.Equal(without.Count + 2, pages.Count);
        Assert.Contains("ĐẠI DIỆN XƯỞNG", pages[without.Count - 1].AllText);
        Assert.Contains("ban ngày", pages[^2].AllText);
        Assert.Contains("buổi tối", pages[^1].AllText);
        Assert.All(pages.TakeLast(2), page => Assert.Contains("Hình minh hoạ", page.AllText));
        Assert.Contains($"Trang {pages.Count}/{pages.Count}", pages[^1].AllText);
        Assert.All(pages, AssertInsideMargins);
        Assert.All(pages, AssertLinesDoNotCollide);
    }

    [Fact]
    public void WriteQuote_ALineLongerThanAPage_ContinuesOnTheNext()
    {
        var words = string.Join(' ', Enumerable.Range(1, 2500).Select(i => $"từ{i}"));
        var pages = Quote(WithLines(new QuoteLine { Description = words, UnitPriceVnd = 1000 }));
        Assert.True(pages.Count >= 3);
        Assert.Contains("từ1 ", InOneLine(pages));
        Assert.Contains("từ2500", TextOf(pages));
        Assert.All(pages, AssertInsideMargins);
    }

    [Fact]
    public void WriteQuote_ShowsTheAgreedAmounts()
    {
        // 2 x 8,450,000 + 900,000 = 17,800,000; less 5% is 16,910,000; VAT 1,691,000.
        var text = InOneLine(Quote(Order(Cafe), Cafe));
        Assert.Contains("17.800.000 đ", text);
        Assert.Contains("-890.000 đ", text);
        Assert.Contains("1.691.000 đ", text);
        Assert.Contains("18.601.000 đ", text);
        Assert.Contains("Mười tám triệu sáu trăm lẻ một nghìn đồng chẵn", text);
        Assert.Contains("BG-2701-003", text);
        Assert.Contains("02/01/2027", text);
    }

    [Fact]
    public void WriteQuote_NeverShowsCostProfitOrNotes()
    {
        var order = Order(Cafe);
        var text = TextOf(Quote(order, Cafe));
        foreach (var secret in new[] { order.Quote.CostVnd, order.Quote.ProfitVnd, order.Quote.Lines[0].CostVnd })
            Assert.DoesNotContain(VietnameseMoney.Format(secret), text);
        Assert.DoesNotContain(order.Notes, text);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WriteQuote_SaysWhenPricesAreSamplesAndTaxIsNotSplit(bool sample)
    {
        var order = Order(Cafe);
        order = order with
        {
            UsesSamplePrices = sample,
            Quote = order.Quote with { VatPercent = sample ? null : 0 },
        };
        var text = TextOf(Quote(order, Cafe));
        Assert.Equal(sample, text.Contains("Theo bảng giá mẫu, xưởng chưa xác nhận giá."));
        Assert.Equal(sample, text.Contains("Giá không tách VAT."));
        Assert.Equal(!sample, text.Contains("VAT 0%"));
    }

    [Theory]
    [InlineData("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==")]
    [InlineData("bm90IGEgcGljdHVyZQ==")]
    public void WriteQuote_AnyLogoFile_StillPrints(string file)
    {
        var logo = Path.Combine(Path.GetTempPath(), $"vietnamnest-{Guid.NewGuid():N}.png");
        File.WriteAllBytes(logo, Convert.FromBase64String(file));
        try
        {
            var shop = Workshop with { LogoPath = logo };
            var pages = Print(path => ShopDocuments.WriteQuote(Order(Cafe), shop, [Cafe], path));
            Assert.Contains(Workshop.Name, TextOf(pages));
        }
        finally
        {
            // Fails on Windows when the picture is still held open.
            File.Delete(logo);
        }
    }

    [Fact]
    public void WriteQuote_ReplacesAnOlderFile()
    {
        var file = Path.Combine(Path.GetTempPath(), $"vietnamnest-{Guid.NewGuid():N}.pdf");
        try
        {
            ShopDocuments.WriteQuote(Order(Cafe), Workshop, [Cafe], file);
            ShopDocuments.WriteQuote(Order(Cafe) with { Number = "BG-2701-004" }, Workshop, [Cafe], file);
            Assert.Contains("BG-2701-004", TextOf(PdfProbe.Open(file)));
            Assert.Single(Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(file) + "*"));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void Papers_TakeTextTypedOnAnyKeyboard()
    {
        // Accents apart from their letters, a cup and a smile, a zero-width space and a line break.
        var typed = "Qua\u0301n A\u0302\u0301m \U0001F600\u200B\r\n\u4F60";
        var pages = Quote(Order(Cafe) with { Customer = new Customer { Name = typed } }, Cafe);
        Assert.Contains(pages[0].Texts, text => text.Text == "Quán Ấm");
        Assert.Contains(pages[0].Texts, text => text.Text == "?");
        Assert.All(pages, page => Assert.Equal(0, page.MissingGlyphs));
    }

    [Fact]
    public void WriteProductionTicket_TellsWhatToMakeAndNeverMoney()
    {
        var order = Order(Cafe);
        var pages = Ticket(order, Cafe);
        var text = InOneLine(pages);
        Assert.DoesNotMatch(new Regex(@"\d\s?đ\b|đồng|VNĐ"), text);
        Assert.Contains(order.Notes, text);
        Assert.Contains("làm 2 bộ", text);
        Assert.Contains($"{2 * Cafe.Leds!.Positions.Count} module", text);
        Assert.Contains($"{Cafe.Leds.RunCount} nhánh", text);
        Assert.Contains("dấu huyền của chữ À", text, StringComparison.OrdinalIgnoreCase);
        foreach (var strip in Cafe.Returns)
            Assert.Contains(PriceText.Number(strip.LengthMm, 1), text);
        foreach (var notice in Cafe.Notices)
            Assert.Contains(notice.Text, text);
        Assert.All(pages, AssertInsideMargins);
        Assert.All(pages, page => Assert.Equal(0, page.MissingGlyphs));
    }

    [Theory]
    [InlineData("mica-sang-formex")]
    [InlineData("inox-hat-chan")]
    [InlineData("mica-formex")]
    [InlineData("alu-khoet")]
    [InlineData("cat-phang")]
    public void WriteProductionTicket_ListsEveryFlatPartOnce(string construction)
    {
        var sign = Sign("ĐÁ Ồ", construction: construction);
        var text = InOneLine(Ticket(Order(sign), sign));
        foreach (var material in sign.Parts.Select(part => part.MaterialId).Distinct())
            Assert.Contains(Prices.Material(material)!.Name, text);
        foreach (var part in sign.Parts.Where(part => part.Id[0] is 'N' or 'K'))
            Assert.Contains(part.Name, text);
    }

    // "K1-1" on the picture was read as a piece of sheet K1, which backs other letters.
    [Fact]
    public void WriteProductionTicket_OfACutOutPanel_ShowsNoCodeThatIsNotInTheList()
    {
        var sign = Sign("ĐÁ Ồ", construction: "alu-khoet");
        var codes = Ticket(Order(sign), sign).SelectMany(page => page.Texts).Select(text => text.Text.Trim())
            .Where(text => Regex.IsMatch(text, @"^[A-Z]*-?\d+-\d+$|^[NK]\d*(-\w+)?$")).Distinct().ToList();
        Assert.NotEmpty(codes);
        Assert.All(codes, code => Assert.Contains(sign.Parts, part => part.Id == code));
    }

    [Fact]
    public void WriteProductionTicket_TellsWhatIsAddedWhereALongSideIsSplit()
    {
        var sign = Sign("IO", 1900, "inox-mat-mica");
        Assert.Contains(sign.Returns, strip => strip.JoinMm == 0);
        var text = InOneLine(Ticket(Order(sign), sign));
        Assert.Contains("đã cộng 15 mm để chồng lên đoạn sau", text);
    }

    [Fact]
    public void WriteProductionTicket_ManyLetters_WritesNoCodeAcrossAnother()
    {
        const string text = "CHUYÊN SỬA CHỮA ĐIỆN NƯỚC ĐIỀU HÒA TỦ LẠNH MÁY GIẶT TẬN NHÀ UY TÍN GIÁ RẺ";
        var sign = Sign(text, 100, "mica-formex");
        var pages = Ticket(Order(sign), sign);
        Assert.Contains("không đủ chỗ ghi hết mã", InOneLine(pages));
        foreach (var page in pages)
        {
            var codes = page.Texts.Where(text => Regex.IsMatch(text.Text.Trim(), @"^\d+-\d+$")).ToList();
            Assert.All(codes, code => Assert.DoesNotContain(codes, other => other != code
                && Math.Abs(other.Y - code.Y) < 1 && Math.Abs(other.X - code.X) < 3));
        }
    }

    [Fact]
    public void WriteDeliveryNote_ListsGoodsWithoutPrices()
    {
        var order = Order(Cafe);
        var quote = order.Quote with
        {
            Lines = [.. order.Quote.Lines, new QuoteLine { Description = "Bù cho đủ giá tối thiểu 200.000 đ" }],
        };
        order = order with { Quote = quote };
        var text = InOneLine(Print(file => ShopDocuments.WriteDeliveryNote(order, Workshop, file)));
        Assert.Contains("Biển “CÀ PHÊ ẤM”", text);
        Assert.Contains("Công lắp tại chỗ", text);
        Assert.Contains("NGƯỜI NHẬN HÀNG", text);
        Assert.Contains("56 phố Thử Nghiệm", text);
        Assert.DoesNotMatch(new Regex(@"\d\s?đ\b"), text);
    }

    [Fact]
    public void WriteDeliveryNote_ForACuttingOrder_CountsPiecesNotMeters()
    {
        var order = WithLines(new QuoteLine { Description = "Cắt Thép 3 mm", Unit = "m", Quantity = 12.5 }) with
        {
            Laser = new LaserJob
            {
                Items =
                [
                    new LaserItem
                    {
                        Name = "Mặt bích", Shape = Region.Circle(0, 0, 60), MaterialId = "thep-3", Quantity = 24,
                    },
                ],
            },
        };
        var page = Print(file => ShopDocuments.WriteDeliveryNote(order, Workshop, file)).Single();
        Assert.Contains("Mặt bích, 120 × 120 mm", page.AllText);
        Assert.Contains(page.Texts, text => text.Text == "24");
        Assert.DoesNotContain("Cắt Thép", page.AllText);
    }

    /// <summary>A worker who is not told bends nothing, and lays a sheet of the shop's own on the machine.</summary>
    [Fact]
    public void Papers_Of_A_Cutting_Order_Name_The_Typed_Work_And_Whose_Sheet_It_Is()
    {
        var bend = QuoteBuilder.Extra("Chấn 4 đường", 80_000, 35_000);
        var order = WithLines(new QuoteLine { Description = "Cắt Thép 3 mm", Unit = "m", Quantity = 12.5 }, bend) with
        {
            Laser = new LaserJob
            {
                Items = [new LaserItem { Name = "Đế", Shape = Region.Rectangle(0, 0, 60, 40), MaterialId = "thep-3" }],
                SheetCharge = SheetCharge.CustomerSupplied,
                Rush = true,
                Extras = [bend],
            },
        };
        var ticket = InOneLine(Ticket(order));
        Assert.Contains("Chấn 4 đường", ticket);
        Assert.Contains("Của khách mang đến", ticket);
        Assert.Contains("Có, làm trước", ticket);
        Assert.DoesNotMatch(new Regex(@"\d\s?đ\b"), ticket);
        var note = InOneLine(Print(file => ShopDocuments.WriteDeliveryNote(order, Workshop, file)));
        Assert.Contains("Chấn 4 đường", note);
        Assert.Contains("giá chỉ gồm công cắt", InOneLine(Quote(order)));
    }

    [Fact]
    public void WriteCuttingSheets_PrintsAPageForEverySheetWithEveryPiece()
    {
        var plans = Plans(Cafe);
        var pages = Print(file => ShopDocuments.WriteCuttingSheets(Order(Cafe), plans, Prices, file));
        var sheets = plans.SelectMany(plan => plan.Sheets).ToList();
        Assert.True(pages.Count >= sheets.Count);
        var text = TextOf(pages);
        foreach (var part in sheets.SelectMany(sheet => sheet.Parts).Select(placed => placed.Part.Id).Distinct())
            Assert.Contains($"{part}  ", text);
        Assert.Contains("chưa thử trên máy thật", text);
        Assert.DoesNotMatch(new Regex(@"\d\s?đ\b"), text);
    }

    [Fact]
    public void WriteCuttingSheets_ManyKindsOfPieces_ListsThemAll()
    {
        var parts = Enumerable.Range(1, 150).Select(i => new CutPart
        {
            Id = $"C{i}",
            Name = $"Chi tiết {i}",
            Shape = Region.Rectangle(0, 0, 50, 40),
            MaterialId = "mica-sua-3",
        });
        var stock = new SheetStock
        {
            Id = "T-001",
            Name = "T-001",
            MaterialId = "mica-sua-3",
            LengthMm = 1600,
            WidthMm = 700,
            OffcutId = "1",
        };
        var placed = parts.Select((part, i) => new PlacedPart(part, 10 + i % 25 * 60, 10 + i / 25 * 50, 0)).ToList();
        var left = new UnplacedPart(placed[0].Part, 3, "Hết tấm.");
        var plan = new CutPlan("mica-sua-3", [new CutSheet(1, stock, placed)], [left]);
        var pages = Print(file => ShopDocuments.WriteCuttingSheets(Order(), [plan], Prices, file));
        var text = TextOf(pages);
        for (var i = 1; i <= 150; i++)
            Assert.Contains($"C{i}  Chi tiết {i}", text.Split('\n'));
        Assert.Contains("lấy tấm thừa T-001", text);
        Assert.Contains("Chưa xếp được 3 cái", text);
    }

    [Fact]
    public void WriteOffcutLabels_PutsEightOnAPage()
    {
        var items = Enumerable.Range(1, 9).Select(i => Offcut(i, i == 9 ? LShape : null)).ToList();
        var pages = Print(file => ShopDocuments.WriteOffcutLabels(items, Prices, file));
        Assert.Equal(2, pages.Count);
        for (var i = 1; i <= 8; i++)
            Assert.Contains(pages[0].Texts, text => text.Text == $"T-{i:000}");
        Assert.Contains("820 × 410 mm", pages[0].AllText);
        Assert.Contains("Mica trắng sữa 3 mm", pages[0].AllText);
        // 900 x 600 over all, 200 high on the right and 300 wide on the left.
        Assert.Contains("Khuyết góc 600 × 400 mm", pages[1].AllText);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WriteQuote_NeverLeavesTheSignaturesAloneOnAPage(bool hasTerms)
    {
        var shop = hasTerms ? Workshop : Workshop with { QuoteTerms = "", PaymentNote = "" };
        for (var count = 18; count < 34; count++)
        {
            var order = WithLines(Enumerable.Range(1, count)
                .Select(i => new QuoteLine { Description = $"Hạng mục {i}", UnitPriceVnd = 1000 }).ToArray());
            var last = Print(file => ShopDocuments.WriteQuote(order, shop, [], file))[^1].AllText;
            Assert.Contains("ĐẠI DIỆN XƯỞNG", last);
            Assert.Contains(hasTerms ? "Điều kiện" : "TỔNG CỘNG", last);
        }
    }

    private static void AssertInsideMargins(PdfProbe page)
    {
        Assert.All(page.Texts, text => Assert.InRange(text.X, 9, page.WidthMm - 9));
        Assert.All(page.Texts, text => Assert.InRange(text.Y, 9, page.HeightMm - 6));
    }

    /// <summary>Text set below other text in the same column keeps a line's distance.</summary>
    private static void AssertLinesDoNotCollide(PdfProbe page)
    {
        foreach (var column in page.Texts.Where(text => text.Text.Length > 0).GroupBy(text => Math.Round(text.X, 1)))
        {
            var heights = column.Select(text => text.Y).Order().ToList();
            Assert.All(heights.Zip(heights.Skip(1)), pair => Assert.True(pair.Second - pair.First > 2.5));
        }
    }
}
