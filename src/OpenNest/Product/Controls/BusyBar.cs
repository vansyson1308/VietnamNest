#nullable enable
using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OpenNest.Product.Controls;

/// <summary>How far a job is: what it is doing and, when known, a share from 0 to 1.</summary>
internal sealed record BusyNote(string Text, double? Share = null);

/// <summary>
/// Shows that something is running and lets the person stop it. Hidden while nothing runs. Work given to
/// it runs off the window's thread; its notes and its end come back on it.
/// </summary>
internal sealed class BusyBar : Control
{
    private const int TrackHeight = 4;

    private readonly System.Windows.Forms.Timer timer = new() { Interval = 30 };
    private readonly LinkButton stop = new("Huỷ");
    private CancellationTokenSource? running;
    private BusyNote note = new("");
    private float phase;

    public BusyBar()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        Size = new Size(320, 52);
        Margin = new Padding(0);
        Visible = false;
        Controls.Add(stop);
        stop.Click += (_, _) => Stop();
        timer.Tick += (_, _) => Animate();
    }

    public bool IsBusy => running is not null;

    /// <summary>Raised when work starts and when it ends, for turning buttons off and on.</summary>
    public event EventHandler? BusyChanged;

    /// <summary>
    /// Runs the work and returns its result, or the default value when the person stopped it. Other errors
    /// are thrown to the caller. Only one job at a time.
    /// </summary>
    public async Task<T?> RunAsync<T>(string text, Func<IProgress<BusyNote>, CancellationToken, Task<T>> work)
    {
        if (running is not null)
            throw new InvalidOperationException("Something is already running.");
        using var source = new CancellationTokenSource();
        Begin(source, text);
        try
        {
            // Made here, so notes arrive on this thread.
            var progress = new Progress<BusyNote>(Report);
            return await Task.Run(() => work(progress, source.Token), source.Token);
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested)
        {
            return default;
        }
        finally
        {
            End();
        }
    }

    public void Stop()
    {
        running?.Cancel();
        stop.Enabled = false;
        note = note with { Text = "Đang dừng..." };
        Invalidate();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        stop.Location = new Point(Width - stop.Width, (Height - TrackHeight - stop.Height) / 2);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Painting.Behind(this));
        var box = new Rectangle(0, 0, stop.Left - Theme.Gap, Height - TrackHeight);
        TextRenderer.DrawText(graphics, note.Text, Theme.Body, box, Theme.Text, Painting.OneLine);
        var track = new Rectangle(0, Height - TrackHeight, Width, TrackHeight);
        using var back = new SolidBrush(Theme.Border);
        using var bar = new SolidBrush(Theme.Accent);
        graphics.FillRectangle(back, track);
        if (note.Share is { } share)
            graphics.FillRectangle(bar, 0, track.Top, (float)(Width * System.Math.Clamp(share, 0, 1)), TrackHeight);
        else
            graphics.FillRectangle(bar, Width * (phase * 1.3f - 0.3f), track.Top, Width * 0.3f, TrackHeight);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            running?.Cancel();
            timer.Dispose();
        }
        base.Dispose(disposing);
    }

    private void Begin(CancellationTokenSource source, string text)
    {
        running = source;
        note = new BusyNote(text);
        phase = 0;
        stop.Enabled = true;
        Visible = true;
        timer.Start();
        BusyChanged?.Invoke(this, EventArgs.Empty);
    }

    private void End()
    {
        running = null;
        if (IsDisposed)
            return;
        timer.Stop();
        Visible = false;
        BusyChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Report(BusyNote next)
    {
        if (running is null or { IsCancellationRequested: true })
            return;
        note = next;
        Invalidate();
    }

    private void Animate()
    {
        phase = (phase + 0.012f) % 1;
        if (note.Share is null)
            Invalidate();
    }
}
