using System.Globalization;
using System.Text.Json;
using ClosedXML.Excel;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Storage;

namespace VietnamNest.Shop.Tests.Pricing;

public sealed class PriceBookExcelTests : IDisposable
{
    private readonly string path = Path.Combine(Path.GetTempPath(), $"bang-gia-{Guid.NewGuid():N}.xlsx");

    public void Dispose() => File.Delete(path);

    [Fact]
    public void Import_ReadsBackEveryValue()
    {
        var book = SamplePrices.Create() with { VatPercent = null, UpdatedOn = default, IsSample = false };
        var developed = book.RetailSigns[0] with { PerDevelopedSquareMeterVnd = 4_200_000 };
        book = book with { RetailSigns = [developed, .. book.RetailSigns.Skip(1)] };
        PriceBookExcel.Export(book, path);
        var import = PriceBookExcel.Import(path);
        Assert.Empty(import.Problems.Select(problem => problem.Message));
        Assert.Equal(JsonSerializer.Serialize(book, ShopJson.Options),
            JsonSerializer.Serialize(import.Book, ShopJson.Options));
    }

    [Fact]
    public void Import_AcceptsNumbersTypedAsText()
    {
        Edit(workbook =>
        {
            var sheets = workbook.Worksheet("Tấm");
            sheets.Cell("K2").Value = "612.000 đ";
            sheets.Cell("D2").Value = "1,8";
            workbook.Worksheet("Chung").Cell("B2").Value = "350000";
        });
        var import = PriceBookExcel.Import(path);
        Assert.Empty(import.Problems.Select(problem => problem.Message));
        Assert.Equal(612_000, import.Book!.Materials[0].Sizes[0].PriceVnd);
        Assert.Equal(1.8, import.Book.Materials[0].ThicknessMm);
        Assert.Equal(350_000, import.Book.MinimumJobVnd);
    }

    [Theory]
    [InlineData("Tấm", "D5", "mỏng", "Trang Tấm, dòng 5, cột Dày (mm): “mỏng” không phải số. Ghi dạng 2.8 hoặc 2,8.")]
    [InlineData("Tấm", "K3", "1.25.000",
        "Trang Tấm, dòng 3, cột Giá tấm (đ): “1.25.000” không phải số tiền. Ghi dạng 1.250.000 hoặc 1250000.")]
    [InlineData("Tấm", "A4", "", "Trang Tấm, dòng 4, cột Mã: đang để trống. Điền vào ô này.")]
    [InlineData("Nguồn", "D2", "75",
        "Trang Nguồn, dòng 2, cột Tải cho phép (W): không được lớn hơn công suất ghi trên vỏ.")]
    [InlineData("LED", "A3", "led-7512-0.72",
        "Trang LED, dòng 3, cột Mã: mã này đã có ở dòng trên. Mỗi mã chỉ một dòng.")]
    public void Import_NamesTheWrongCell(string sheet, string cell, string value, string message)
    {
        Edit(workbook => workbook.Worksheet(sheet).Cell(cell).Value = value);
        var import = PriceBookExcel.Import(path);
        Assert.Null(import.Book);
        Assert.Equal(message, import.Problems.Single().Message);
    }

    [Theory]
    [InlineData("Tấm", "C2", "Giấy", "không có trong danh sách")]
    [InlineData("Tấm", "K2", "-5", "phải từ 0")]
    [InlineData("Giá khách", "F3", "200", "chồng nhau")]
    [InlineData("Giá thợ", "G2", "100", "phải lớn hơn")]
    [InlineData("Chung", "B12", "7", "thuế chỉ nhận 0, 8, 10")]
    [InlineData("Chung", "A3", "Tên khác", "thiếu dòng “Lấy gấp thêm (%)”")]
    [InlineData("Thành chữ", "D2", "khong-co", "trang Tấm không có mã đó")]
    [InlineData("Giá cắt", "B3", "0.5", "đã có ở dòng trên")]
    [InlineData("Tấm", "E1", "Sắc", "thiếu cột này")]
    public void Import_ExplainsWhatIsWrong(string sheet, string cell, string value, string expected)
    {
        Edit(workbook => workbook.Worksheet(sheet).Cell(cell).Value =
            double.TryParse(value, CultureInfo.InvariantCulture, out var number) ? number : value);
        var import = PriceBookExcel.Import(path);
        Assert.Null(import.Book);
        Assert.Contains(import.Problems, problem => problem.Message.Contains(expected));
    }

    [Fact]
    public void Import_ReportsSizesThatDisagreeAboutTheirMaterial()
    {
        Edit(workbook =>
        {
            var sheet = workbook.Worksheet("Tấm");
            var row = sheet.RowsUsed().Last(row => row.Cell(1).GetString() == "alu-3").RowNumber();
            sheet.Cell(row, 4).Value = 4;
        });
        Assert.Contains("khác dòng", PriceBookExcel.Import(path).Problems.Single().Text);
    }

    [Fact]
    public void Import_ReportsAMissingSheetAndAFileThatIsNotExcel()
    {
        Edit(workbook => workbook.Worksheet("LED").Delete());
        Assert.Equal("Trang LED: không có trang này trong file. Xuất bảng giá ra file mới rồi sửa.",
            PriceBookExcel.Import(path).Problems.Single().Message);
        File.WriteAllText(path, "không phải Excel");
        Assert.Contains("không mở được", PriceBookExcel.Import(path).Problems.Single().Text);
        Assert.Null(PriceBookExcel.Import(path + "x").Book);
    }

    private void Edit(Action<XLWorkbook> change)
    {
        PriceBookExcel.Export(SamplePrices.Create(), path);
        using var workbook = new XLWorkbook(path);
        change(workbook);
        workbook.Save();
    }
}
