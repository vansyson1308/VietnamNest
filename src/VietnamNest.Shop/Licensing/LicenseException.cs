namespace VietnamNest.Shop.Licensing;

/// <summary>A license key that cannot be used. The message is Vietnamese and says what to do next.</summary>
public sealed class LicenseException(string message) : Exception(message);
