#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Importing;
using VietnamNest.Shop.LaserQuotes;

namespace OpenNest.Product.Pages.Laser;

/// <summary>
/// Reads the files the desk waits for, off the window's thread, and fills them in a few times a second
/// rather than one by one. Keeps the drawings for the close-up view.
/// </summary>
internal sealed class FileReader : IDisposable
{
    private readonly LaserDesk desk;
    private readonly BusyBar busy;
    private readonly Dictionary<string, (FileChoices Choices, ImportedDrawing Drawing)> drawings = [];
    private readonly ConcurrentQueue<(LaserFile File, ReadFile Read)> finished = new();
    private readonly HashSet<string> looking = [];
    private readonly CancellationTokenSource closing = new();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 150 };
    private bool isReading;

    public FileReader(LaserDesk desk, BusyBar busy)
    {
        this.desk = desk;
        this.busy = busy;
        timer.Tick += (_, _) => FillFinished();
    }

    /// <summary>A drawing asked for with <see cref="Look"/> is ready.</summary>
    public event EventHandler? DrawingReady;

    /// <summary>The drawing as the file's choices read it, or null when it was not read since the app opened.</summary>
    public ImportedDrawing? DrawingOf(LaserFile file) =>
        drawings.TryGetValue(file.Id, out var known) && ReferenceEquals(known.Choices, file.Choices)
            ? known.Drawing
            : null;

    /// <summary>Reads what is waiting; files that arrive meanwhile are read right after.</summary>
    public async Task ReadWaitingAsync()
    {
        // Filling in results changes the desk, which asks for the next reading before this one has ended.
        if (isReading)
            return;
        isReading = true;
        try
        {
            await ReadAllAsync();
        }
        finally
        {
            isReading = false;
        }
    }

    private async Task ReadAllAsync()
    {
        while (!busy.IsBusy && desk.Draft.Files.Where(file => file.IsReading).ToList() is { Count: > 0 } files)
        {
            timer.Start();
            var isDone = await busy.RunAsync("Đang đọc file…", (progress, cancel) => Read(files, progress, cancel));
            if (closing.IsCancellationRequested)
                return;
            timer.Stop();
            FillFinished();
            if (!isDone)
                desk.StopReading();
        }
    }

    /// <summary>Reads a file only to look at it; its rows stay as they are.</summary>
    public async void Look(LaserFile file)
    {
        if (!looking.Add(file.Id))
            return;
        var drawing = await Task.Run(() => DrawingImporter.Import(file.Path!, file.Choices.ToSettings()));
        looking.Remove(file.Id);
        if (closing.IsCancellationRequested)
            return;
        drawings[file.Id] = (file.Choices, drawing);
        DrawingReady?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        closing.Cancel();
        timer.Dispose();
    }

    private Task<bool> Read(List<LaserFile> files, IProgress<BusyNote> progress, CancellationToken cancel)
    {
        var byId = files.ToDictionary(file => file.Id);
        var count = 0;
        LaserIntake.Read(files, desk.Materials, read =>
        {
            finished.Enqueue((byId[read.FileId], read));
            var done = Interlocked.Increment(ref count);
            progress.Report(new BusyNote($"Đang đọc {done}/{files.Count} file", (double)done / files.Count));
        }, cancel);
        return Task.FromResult(true);
    }

    private void FillFinished()
    {
        var reads = new List<ReadFile>();
        while (finished.TryDequeue(out var item))
        {
            // Choices changed while it was being read: this result is out of date and it is read again.
            var current = desk.Draft.Files.FirstOrDefault(file => file.Id == item.File.Id);
            if (current is null || !ReferenceEquals(current.Choices, item.File.Choices))
                continue;
            drawings[item.File.Id] = (item.File.Choices, item.Read.Drawing);
            reads.Add(item.Read);
        }
        if (reads.Count > 0)
            desk.Fill(reads);
    }
}
