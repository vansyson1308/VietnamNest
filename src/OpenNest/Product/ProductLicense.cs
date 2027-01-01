#nullable enable
using System.Windows.Forms;
using VietnamNest.Shop.Licensing;

namespace OpenNest.Product
{
    /// <summary>This copy's trial or license, shared by every window.</summary>
    internal static class ProductLicense
    {
        public static LicenseService Service { get; } = new(AppDataDirectory.Path, ProductInfo.LicensePublicKey);

        /// <summary>
        /// Call it before making a new order or a machine file. When the trial is over it says so and offers
        /// to enter a key; false means stop.
        /// </summary>
        public static bool Allows(IWin32Window? owner, LicensedAction action)
        {
            if (Service.WhyBlocked(action) is not { } reason)
                return true;
            using var form = new LicenseKeyForm(reason);
            form.ShowDialog(owner);
            return Service.WhyBlocked(action) is null;
        }
    }
}
