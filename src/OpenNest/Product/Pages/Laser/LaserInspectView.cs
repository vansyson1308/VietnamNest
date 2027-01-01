#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Importing;
using VietnamNest.Shop.LaserQuotes;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Laser;

/// <summary>
/// One file up close: what was wrong, what was put right, where it is, and the choices that change how
/// the file is read.
/// </summary>
internal sealed class LaserInspectView : Panel
{
    private const int DetailsWidth = 330;

    private readonly LaserDesk desk;
    private readonly Func<LaserFile, ImportedDrawing?> drawingOf;
    private readonly ChoiceBox files = new() { Hint = "Chọn file", AccessibleName = "File đang xem" };
    private readonly QuietButton next = new("File cần xem tiếp", IconKind.Right);
    private readonly TabStrip sides = new();
    private readonly ShapeView picture = new() { Dock = DockStyle.Fill };
    private readonly Card details = new() { Dock = DockStyle.Right, Width = DetailsWidth, Margin = new Padding(0) };
    private readonly Panel scroll = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private string? fileId;
    private ImportedDrawing? shownDrawing;
    private LaserFile? shownFile;
    private FileIssue? chosenIssue;

    public LaserInspectView(LaserDesk desk, Func<LaserFile, ImportedDrawing?> drawingOf)
    {
        this.desk = desk;
        this.drawingOf = drawingOf;
        sides.SetNames(["Sau khi sửa", "Như khách gửi"]);
        var top = Ui.Columns(Theme.Gap, [1], files, next, sides);
        top.Dock = DockStyle.Top;
        top.Padding = new Padding(0, 0, 0, Theme.Gap + 4);
        details.Padding = new Padding(Theme.Space, Theme.Space, 4, Theme.Space);
        details.Controls.Add(scroll);
        Controls.Add(picture);
        Controls.Add(new Panel { Dock = DockStyle.Right, Width = Theme.Gap + 4 });
        Controls.Add(details);
        Controls.Add(top);
        (top.TabIndex, picture.TabIndex, details.TabIndex) = (0, 1, 2);

        files.Picked += (_, _) => Open(((FileItem)files.SelectedValue!).Id);
        next.Click += (_, _) => OpenNext();
        sides.Picked += (_, _) => ShowPicture(true);
        picture.PaintOver += (graphics, map) => FileScene.DrawMarkers(graphics, map, IssuesOnPicture(), chosenIssue);
    }

    /// <summary>A file's shapes are needed and it has not been read since the app opened.</summary>
    public event Action<LaserFile>? DrawingNeeded;

    public void Open(string id)
    {
        fileId = id;
        ShowDesk();
    }

    public void ShowDesk()
    {
        var all = desk.Draft.Files;
        files.SetItems(all.Select(file => new FileItem(file.Id, file.Name)), item => item.Name);
        var file = all.FirstOrDefault(known => known.Id == fileId) ?? all.FirstOrDefault(NeedsLook)
            ?? all.FirstOrDefault();
        fileId = file?.Id;
        files.Select(file is null ? null : new FileItem(file.Id, file.Name));
        next.Enabled = all.Any(other => other.Id != fileId && NeedsLook(other));
        if (file is null)
            return;

        var drawing = drawingOf(file);
        if (drawing is null && file is { Path: not null, IsReading: false })
            DrawingNeeded?.Invoke(file);
        if (file == shownFile && drawing == shownDrawing)
            return;
        var isSameFile = file.Id == shownFile?.Id;
        (shownFile, shownDrawing, chosenIssue) = (file, drawing, null);
        sides.Enabled = drawing is { Failed: false };
        if (!isSameFile)
            sides.SelectedIndex = 0;
        ShowPicture(isSameFile);
        ShowDetails(file, drawing);
    }

    private static bool NeedsLook(LaserFile file) =>
        file.Fault.Length > 0 || file.SizeDoubt.Length > 0 || file.Doubts.Count > 0;

    private void OpenNext()
    {
        var all = desk.Draft.Files;
        var at = all.ToList().FindIndex(file => file.Id == fileId);
        var following = all.Skip(at + 1).Concat(all.Take(System.Math.Max(0, at))).FirstOrDefault(NeedsLook);
        if (following is not null)
            Open(following.Id);
    }

    private void ShowPicture(bool keepView)
    {
        picture.EmptyText = shownFile?.IsReading == true ? "Đang đọc file…" : "Không có hình nào để xem.";
        picture.Show(shownDrawing is { Failed: false } drawing
            ? sides.SelectedIndex == 0 ? FileScene.After(drawing) : FileScene.Before(drawing)
            : FileScene.Pieces(shownFile?.Rows ?? []), keepView);
    }

    private IEnumerable<FileIssue> IssuesOnPicture() => shownDrawing is { Failed: false } drawing
        ? drawing.Issues.Where(issue => issue == chosenIssue
            || (sides.SelectedIndex == 1 ? issue.Level != NoticeLevel.Info || issue.Kind == IssueKind.Gap
                : !issue.Fixed && issue.Level != NoticeLevel.Info))
        : [];

    private void GoTo(FileIssue issue)
    {
        chosenIssue = issue;
        if (issue.X is not null && issue.Y is not null)
            picture.ZoomTo(FileScene.Around(issue, shownDrawing!));
        picture.Invalidate();
    }

    private void ShowDetails(LaserFile file, ImportedDrawing? drawing)
    {
        scroll.SuspendLayout();
        foreach (var old in scroll.Controls.Cast<Control>().ToList())
            old.Dispose();
        var content = new FileDetails(desk, file, drawing);
        content.IssueClicked += GoTo;
        content.Panel.Dock = DockStyle.Top;
        content.Panel.Padding = new Padding(0, 0, Theme.Gap + 4, 0);
        scroll.Controls.Add(content.Panel);
        scroll.ResumeLayout();
    }

    /// <summary>Equal by value, so the list finds the file again after every change.</summary>
    private sealed record FileItem(string Id, string Name);
}
