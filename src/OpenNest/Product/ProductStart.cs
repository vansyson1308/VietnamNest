#nullable enable
using OpenNest.Localization;

namespace OpenNest.Product
{
    /// <summary>What this edition sets up before any window opens.</summary>
    internal static class ProductStart
    {
        /// <summary>Call it first, before the language is chosen or a control is created.</summary>
        public static void Prepare()
        {
            CrashGuard.Start();
            Tr.NameProduct(ProductInfo.Name);
        }
    }
}
