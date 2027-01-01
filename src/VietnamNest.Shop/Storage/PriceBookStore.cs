using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Storage;

/// <summary>The shop's price book. Until the shop saves one, the sample prices stand in.</summary>
public sealed class PriceBookStore(ShopFolder folder)
{
    private const int NewestVersion = 1;

    private readonly JsonStore<PriceBook> store =
        new(folder, folder.PriceBookFile, SamplePrices.Create, book => book.Version, NewestVersion);

    public Loaded<PriceBook> Load() => store.Load();

    /// <summary>Saves the prices as the shop's own and returns them as saved.</summary>
    public PriceBook Save(PriceBook book)
    {
        var own = book with
        {
            Version = NewestVersion,
            IsSample = false,
            UpdatedOn = DateOnly.FromDateTime(folder.Now),
        };
        store.Save(own);
        return own;
    }
}
