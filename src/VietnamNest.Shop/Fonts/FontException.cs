namespace VietnamNest.Shop.Fonts;

/// <summary>A font that cannot be used, with a Vietnamese sentence the shop can act on.</summary>
public sealed class FontException : Exception
{
    public FontException(string message) : base(message)
    {
    }

    internal static FontException Damaged() =>
        new("File font bị hỏng, không đọc được. Chọn font khác hoặc cài lại font này.");
}
