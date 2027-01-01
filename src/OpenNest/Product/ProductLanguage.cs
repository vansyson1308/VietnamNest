using System;
using System.Globalization;
using System.IO;
using System.Threading;
using OpenNest.Localization;
using OpenNest.Translated;

namespace OpenNest.Product
{
    /// <summary>
    /// The language the app opens in, Vietnamese unless this PC's settings say otherwise, and the
    /// number formats that go with it.
    /// </summary>
    internal static class ProductLanguage
    {
        /// <summary>Names the language for one process ("vi" or "en"), over the saved choice.</summary>
        internal const string Variable = "OPENNEST_LANGUAGE";

        private static string SavedPath => AppDataDirectory.Combine("language.txt");

        /// <summary>Call before the first window: texts already shown keep their language.</summary>
        internal static void Apply()
        {
            var language = Chosen();
            Tr.Use(language);
            if (Tr.Language != "vi")
                return;
            var culture = Culture();
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = culture;
            TranslatedWindows.Watch();
            FirstStart.Prepare();
        }

        /// <summary>Saves the choice for the next start.</summary>
        internal static void Save(string language)
        {
            Directory.CreateDirectory(AppDataDirectory.Path);
            File.WriteAllText(SavedPath, language);
        }

        /// <summary>
        /// Vietnamese dates and money, with the decimal point CAD programs and machine controls in
        /// Vietnam show. A decimal comma would make a typed 0.15 mm kerf read as 15, because the
        /// Vietnamese thousands separator is the point; so lengths take a point and nothing else,
        /// and money is written 1.234.567.
        /// </summary>
        internal static CultureInfo Culture()
        {
            var culture = (CultureInfo)CultureInfo.GetCultureInfo("vi-VN").Clone();
            var numbers = culture.NumberFormat;
            numbers.NumberDecimalSeparator = ".";
            numbers.NumberGroupSeparator = " ";
            numbers.PercentDecimalSeparator = ".";
            numbers.PercentGroupSeparator = " ";
            numbers.CurrencyDecimalDigits = 0;
            numbers.CurrencyDecimalSeparator = ",";
            numbers.CurrencyGroupSeparator = ".";
            numbers.CurrencySymbol = "đ";
            numbers.CurrencyPositivePattern = 3; // 1.234.567 đ
            numbers.CurrencyNegativePattern = 8; // -1.234.567 đ
            culture.DateTimeFormat.ShortDatePattern = "dd/MM/yyyy";
            return CultureInfo.ReadOnly(culture);
        }

        private static string Chosen()
        {
            var named = Environment.GetEnvironmentVariable(Variable);
            if (!string.IsNullOrWhiteSpace(named))
                return named.Trim();
            try
            {
                return File.Exists(SavedPath) ? File.ReadAllText(SavedPath).Trim() : "vi";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return "vi";
            }
        }
    }
}
