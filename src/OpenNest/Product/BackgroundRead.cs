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
    /// <param name="onEnd">Runs first when it is over, however it ended.</param>
    public async void Start<T>(Func<T> read, Action<T> show, Action<ShopDataException>? onFailed = null,
        Action? onEnd = null)
    {
        var mine = ++newest;
        IsRunning = true;
        try
        {
            var result = await Result(read, mine, onEnd);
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

    private async Task<T> Result<T>(Func<T> read, int mine, Action? onEnd)
    {
        try
        {
            return await Task.Run(read);
        }
        finally
        {
            if (mine == newest && !owner.IsDisposed)
                onEnd?.Invoke();
        }
    }
}
