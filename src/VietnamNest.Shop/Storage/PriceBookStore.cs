using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Storage;

/// <summary>The shop's price book. Until the shop saves one, the sample prices stand in.</summary>
public sealed class PriceBookStore(ShopFolder folder)
{
    private const int NewestVersion = 1;

    private readonly JsonStore<PriceBook> store =
        new(folder, folder.PriceBookFile, SamplePrices.Create, book => book.Version, NewestVersion);

    public Loaded<PriceBook> Load() => store.Load();

    /// <summary>
    /// Saves the prices and returns them as saved. They count as the shop's own unless
    /// <paramref name="isSample"/> says the shop has not confirmed them yet.
    /// </summary>
    public PriceBook Save(PriceBook book, bool isSample = false)
    {
        var own = book with
        {
            Version = NewestVersion,
            IsSample = isSample,
            UpdatedOn = DateOnly.FromDateTime(folder.Now),
        };
        store.Save(own);
        return own;
    }
}
