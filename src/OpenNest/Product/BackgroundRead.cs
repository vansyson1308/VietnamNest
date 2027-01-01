#nullable enable
using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using VietnamNest.Shop.Storage;

namespace OpenNest.Product;

/// <summary>
/// Reads or works something out off the window's thread and shows the result on it. When asked again
/// before it is done, only the newest result is shown.
/// </summary>
internal sealed class BackgroundRead(Control owner)
{
    private int newest;

    public bool IsRunning { get; private set; }

    /// <param name="onFailed">What to do with a failure of the shop's files; null tells the person.</param>
    public async void Start<T>(Func<T> read, Action<T> show, Action<ShopDataException>? onFailed = null)
    {
        var mine = ++newest;
        IsRunning = true;
        try
        {
            var result = await Task.Run(read);
            if (mine == newest && !owner.IsDisposed)
                show(result);
        }
        catch (ShopDataException error) when (mine == newest && !owner.IsDisposed)
        {
            if (onFailed is null)
                Ui.Tell(owner, error.Message);
            else
                onFailed(error);
        }
        catch (ShopDataException)
        {
            // An older question; the newer one reports for itself.
        }
        finally
        {
            if (mine == newest)
                IsRunning = false;
        }
    }
}
