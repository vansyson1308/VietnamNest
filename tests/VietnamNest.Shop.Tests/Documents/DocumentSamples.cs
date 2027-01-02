using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Documents;
using VietnamNest.Shop.Fonts;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Tests.Fonts;

namespace VietnamNest.Shop.Tests.Documents;

/// <summary>Made-up orders, and a folder for what is printed from them.</summary>
internal static class DocumentSamples
{
    public static PriceBook Prices { get; } = SamplePrices.Create();

    public static ShopProfile Workshop { get; } = new()
    {
        Name = "Xưởng biển hiệu Ánh Dương",
        Address = "Số 12 ngõ 34 đường Mẫu, phường Ví Dụ, Hà Nội",
        Phone = "0900 000 001",
        Email = "xuong@example.com",
        TaxCode = "0100000001",
        PaymentNote = "Chuyển khoản: Ngân hàng Mẫu, số tài khoản 000 111 222.",
        QuoteTerms = "Báo giá có hiệu lực 15 ngày.\nĐặt cọc 50% khi chốt, phần còn lại trả khi lắp xong.",
    };

    public static SignBuild Sign(string text = "CÀ PHÊ ẤM", double height = 300,
        string construction = "mica-sang-nhom", int quantity = 1, PanelSpec? panel = null, string? second = null)
    {
        var lines = new List<SignLine> { Line(text, height) };
        if (second is not null)
            lines.Add(Line(second, height / 3));
        var spec = new SignSpec
        {
            Name = text,
            Lines = lines,
            Construction = SignConstructions.Defaults(Prices).Single(kind => kind.Id == construction),
            Quantity = quantity,
            Panel = panel,
        };
        var artwork = new TextShaper().Shape(lines).Artwork;
        var font = FontFile.Open(TestFonts.Bold);
        var names = artwork.Glyphs.Select(glyph => (IReadOnlyList<string>)Diacritics
            .NamePieces(font, glyph.Text[0], glyph.Shape).Select(piece => piece.Name).ToList()).ToList();
        return SignBuilder.Build(spec, artwork, Prices, names);
    }

    public static Order Order(params SignBuild[] signs) => new()
    {
        Id = "mau",
        Number = "BG-2701-003",
        CreatedAt = new DateTime(2027, 1, 2, 9, 30, 0),
        DueOn = new DateOnly(2027, 1, 12),
        Notes = "Gọi trước khi tới lắp.",
        Customer = new Customer
        {
            Name = "Quán cà phê Ấm",
            Phone = "0900 000 002",
            Address = "56 phố Thử Nghiệm, Hà Nội",
        },
        Signs = signs.Select(sign => sign.Spec).ToList(),
        Quote = new Quote
        {
            Lines =
            [
                .. signs.Select(sign => new QuoteLine
                {
                    Description = $"Biển “{sign.Spec.Name}”, {sign.Spec.Construction.Name}",
                    Unit = "bộ",
                    Quantity = sign.Spec.Quantity,
                    UnitPriceVnd = 8_450_000,
                    CostVnd = 5_123_457,
                }),
                QuoteBuilder.Extra("Công lắp tại chỗ, có giàn giáo", 900_000),
            ],
            DiscountPercent = 5,
            VatPercent = 10,
        },
        UsesSamplePrices = true,
    };

    /// <summary>Every part side by side on sheets of its material, without looking for a good layout.</summary>
    public static IReadOnlyList<CutPlan> Plans(params SignBuild[] signs) => signs
        .SelectMany(sign => sign.Parts.Select(part => part with { Quantity = part.Quantity * sign.Spec.Quantity }))
        .GroupBy(part => part.MaterialId)
        .Select(group => new CutPlan(group.Key, InRows(group.Key, group.ToList()), []))
        .ToList();

    public static Offcut Offcut(int number, Region? shape = null) => new()
    {
        Id = $"{number}",
        Code = $"T-{number:000}",
        MaterialId = "mica-sua-3",
        Shape = shape ?? Region.Rectangle(0, 0, 820, 410),
        CreatedAt = new DateTime(2027, 1, 2),
        FromOrder = "BG-2701-003",
        Shelf = "K2",
    };

    public static Region LShape { get; } = Region.Rectangle(0, 0, 900, 200).Union(Region.Rectangle(0, 0, 300, 600));

    private static SignLine Line(string text, double height) =>
        new() { Text = text, Font = new FontChoice("DejaVu Sans", "Bold", TestFonts.Bold), CapHeightMm = height };

    private static List<CutSheet> InRows(string material, List<CutPart> parts)
    {
        const double length = 2440, width = 1220, gap = 5;
        var stock = new SheetStock
        {
            Id = material,
            Name = "Tấm nguyên",
            MaterialId = material,
            LengthMm = length,
            WidthMm = width,
        };
        var sheets = new List<List<PlacedPart>> { new() };
        var (x, y, rowHeight) = (gap, gap, 0.0);
        foreach (var part in parts.SelectMany(part => Enumerable.Repeat(part, part.Quantity)))
        {
            if (x + part.Shape.Width > length - gap)
                (x, y, rowHeight) = (gap, y + rowHeight + gap, 0);
            if (y + part.Shape.Height > width - gap)
            {
                sheets.Add([]);
                (x, y, rowHeight) = (gap, gap, 0);
            }
            sheets[^1].Add(new PlacedPart(part, x - part.Shape.MinX, y - part.Shape.MinY, 0));
            x += part.Shape.Width + gap;
            rowHeight = Math.Max(rowHeight, part.Shape.Height);
        }
        return sheets.Select((placed, i) => new CutSheet(i + 1, stock, placed)).ToList();
    }

    /// <summary>Writes a document to a temporary file and reads it back.</summary>
    public static IReadOnlyList<PdfProbe> Print(Action<string> write)
    {
        var file = Path.Combine(Path.GetTempPath(), $"vietnamnest-{Guid.NewGuid():N}.pdf");
        try
        {
            write(file);
            return PdfProbe.Open(file);
        }
        finally
        {
            File.Delete(file);
        }
    }

    public static IReadOnlyList<PdfProbe> Template(SignBuild sign, TemplateSettings settings) =>
        Print(file => ShopDocuments.WriteInstallTemplate(sign, Workshop, settings, file));
}
