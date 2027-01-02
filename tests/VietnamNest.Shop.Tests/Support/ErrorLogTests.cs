using VietnamNest.Shop.Support;
using VietnamNest.Shop.Tests.Storage;

namespace VietnamNest.Shop.Tests.Support;

public sealed class ErrorLogTests : IDisposable
{
    private readonly TestFolder folder = new();

    public void Dispose() => folder.Dispose();

    [Fact]
    public void Write_KeepsTheErrorItsCauseAndWhatWasGoingOn()
    {
        var error = new InvalidOperationException("Không đọc được tấm", new IOException("disk"));
        var path = Open().Write(error, "Xuất file cắt")!;
        var text = File.ReadAllText(path);
        Assert.EndsWith("loi-20270115.txt", path);
        foreach (var part in new[] { "Xuất file cắt", "Không đọc được tấm", "System.IO.IOException: disk", "9.8.7" })
            Assert.Contains(part, text);
    }

    [Fact]
    public void Write_KeepsTheLastThirtyDays()
    {
        for (var day = 0; day < 40; day++)
        {
            Open().Write(new IOException(), "");
            folder.Clock.Now = folder.Clock.Now.AddDays(1);
        }
        var files = Directory.GetFiles(Open().Folder).Select(Path.GetFileName).Order().ToList();
        Assert.Equal(30, files.Count);
        Assert.Equal(("loi-20270125.txt", "loi-20270223.txt"), (files[0], files[^1]));
    }

    [Fact]
    public void Write_GivesUpQuietlyWhenTheFolderCannotBeMade()
    {
        var blocker = folder.PathOf("tep");
        File.WriteAllText(blocker, "");
        Assert.Null(new ErrorLog(Path.Combine(blocker, "nhat-ky"), "1.0.0").Write(new IOException(), ""));
    }

    [Fact]
    public void WriteAbandoned_LeavesOutWorkThatWasToldToStop()
    {
        var stopped = new AggregateException(new OperationCanceledException(), new TaskCanceledException());
        Assert.Null(Open().WriteAbandoned(stopped, ""));
        Assert.False(Directory.Exists(Open().Folder));

        var path = Open().WriteAbandoned(new AggregateException(stopped, new IOException("disk")), "Xếp tấm")!;
        var text = File.ReadAllText(path);
        Assert.Contains("System.IO.IOException: disk", text);
        Assert.DoesNotContain("Canceled", text);
    }

    private ErrorLog Open() => new(folder.PathOf("nhat-ky"), "9.8.7", folder.Clock);
}
