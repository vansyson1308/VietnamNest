#nullable enable
namespace OpenNest.Product.Pages.Signs.Model;

/// <summary>What the one big button does next.</summary>
public enum SignStep
{
    /// <summary>Nothing to work with yet.</summary>
    Type,
    LayOut,
    SaveAndPrint,
    Export,
    MarkCut,
    StartNew,
}

public static class SignSteps
{
    public static string ButtonText(SignStep step) => step switch
    {
        SignStep.SaveAndPrint => "Lưu và in báo giá",
        SignStep.Export => "Xuất file cắt",
        SignStep.MarkCut => "Đã cắt xong",
        SignStep.StartNew => "Làm biển mới",
        _ => "Xếp tấm",
    };

    /// <summary>One line under the button: what it will do.</summary>
    public static string Hint(SignStep step) => step switch
    {
        SignStep.Type => "Gõ chữ trên biển trước đã.",
        SignStep.LayOut => "Xếp các chi tiết lên tấm để biết đúng số tấm và giá vốn.",
        SignStep.SaveAndPrint => "Lưu đơn rồi mở báo giá PDF để gửi khách.",
        SignStep.Export => "Ghi file cho máy cắt vào USB hoặc thư mục.",
        SignStep.MarkCut => "Trừ tấm đã dùng, cất tấm thừa vào kho.",
        _ => "Đơn này đã cắt xong.",
    };
}
