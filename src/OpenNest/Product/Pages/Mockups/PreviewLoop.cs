#nullable enable
using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OpenNest.Product.Pages.Mockups;

/// <summary>
/// Draws the newest state again and again in the background, one picture at a time: while something is
/// dragged, states in between that nobody waited for are passed over.
/// </summary>
internal sealed class PreviewLoop(Control owner, Action<Bitmap?> show)
{
    private Func<Bitmap?>? next;

    public bool IsRunning { get; private set; }

    /// <summary>Call on the window's thread. The work must only use what it was given.</summary>
    public async void Ask(Func<Bitmap?> draw)
    {
        next = draw;
        if (IsRunning)
            return;
        IsRunning = true;
        try
        {
            while (next is { } work && !owner.IsDisposed)
            {
                next = null;
                var picture = await Task.Run(work);
                if (owner.IsDisposed)
                    picture?.Dispose();
                else
                    show(picture);
            }
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // The last good picture stays; the next change tries again.
            Trace.TraceError(error.ToString());
        }
        finally
        {
            IsRunning = false;
        }
    }
}
