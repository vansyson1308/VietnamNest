#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Importing;
using VietnamNest.Shop.LaserQuotes;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Laser;

/// <summary>The column beside a file's picture: faults, size and what each layer is for.</summary>
internal sealed class FileDetails
{
    private const int MostIssues = 12;
    private const int MostLayers = 30;

    private static readonly (PathUse Use, string Name)[] Uses =
        [(PathUse.Cut, "Cắt đứt"), (PathUse.Engrave, "Khắc"), (PathUse.Guide, "Bỏ qua")];

    private readonly LaserDesk desk;
    private readonly LaserFile file;
    private readonly List<Control> parts = [];

    public FileDetails(LaserDesk desk, LaserFile file, ImportedDrawing? drawing)
    {
        this.desk = desk;
        this.file = file;
        if (file.Fault.Length > 0)
            AddNotices([new Notice(NoticeLevel.Problem, file.Fault)]);
        if (drawing is { Failed: false })
            AddDrawing(drawing);
        else if (file.Path is null)
        {
            parts.Add(Ui.Muted("Đơn mở lại chỉ giữ hình đã sạch. Muốn đổi cỡ hoặc lớp cắt thì bỏ dòng này rồi "
                + "thả lại file gốc."));
        }
        Panel = Ui.Stack(Theme.Space, [.. parts]);
    }

    public Control Panel { get; }

    public event Action<FileIssue>? IssueClicked;

    private bool CanChange => file is { Path: not null } && !desk.View.IsLocked;

    private void AddDrawing(ImportedDrawing drawing)
    {
        AddIssues(drawing);
        AddRepairs(drawing);
        AddSize(drawing);
        AddLayers(drawing);
        if (drawing.PageCount > 1)
            AddPages(drawing);
    }

    private void AddIssues(ImportedDrawing drawing)
    {
        var open = drawing.Issues.Where(issue => !issue.Fixed && issue.Level != NoticeLevel.Info
            && issue.Kind != IssueKind.WrongSize).OrderByDescending(issue => issue.Level).ToList();
        var notes = drawing.ReadingNotes.OrderByDescending(note => note.Level).ToList();
        if (open.Count == 0)
        {
            parts.Add(notes.Any(note => note.Level != NoticeLevel.Info)
                ? Ui.Section("File có phần chưa đọc được")
                : Ui.Text("File sạch, cắt được.", Theme.BodyBold, Theme.Good));
            if (notes.Count > 0)
                AddNotices(notes);
            return;
        }
        parts.Add(Ui.Section(open.Count == 1 ? "1 chỗ cần xem" : $"{open.Count} chỗ cần xem"));
        var list = AddNotices(open.Take(MostIssues)
            .Select((issue, i) => new Notice(issue.Level, issue.Text) { Glyphs = [i] }).ToList());
        list.NoticeClicked += notice => IssueClicked?.Invoke(open[notice.Glyphs[0]]);
        Ui.Tip(list, "Bấm vào để phóng tới chỗ đó");
        if (notes.Count > 0)
            AddNotices(notes);
        if (FileReport.JoinAllGaps(drawing) is { } gap)
        {
            AddButton($"Nối các chỗ hở đến {Number(gap)} mm", IconKind.Check,
                choices => choices with { JoinGapMm = gap });
        }
        if (open.Any(issue => issue.Kind == IssueKind.FrameAroundParts))
            AddButton("Bỏ khung", IconKind.Close, choices => choices with { RemoveFrame = true });
    }

    private void AddRepairs(ImportedDrawing drawing)
    {
        var repairs = FileReport.Repairs(drawing);
        if (repairs.Count > 0)
            parts.Add(Ui.Text(string.Join("\n", repairs), Theme.Small, Theme.Good));
    }

    private void AddSize(ImportedDrawing drawing)
    {
        parts.Add(Ui.Section("Cỡ thật"));
        if (file.SizeDoubt.Length > 0)
            AddNotices([new Notice(NoticeLevel.Problem, file.SizeDoubt)]);
        var sizes = FileReport.Sizes(drawing, file.Choices);
        var choice = new ChoiceBox { Enabled = CanChange, AccessibleName = "Cỡ thật của hình" };
        choice.SetItems(sizes, size => size.Factor == 1
            ? size.SizeText
            : $"{size.Name}: {size.SizeText}{(size.IsLikely ? " (có lẽ đúng)" : "")}");
        choice.SelectedIndex = 0;
        choice.Picked += (_, _) => ScaleBy(((SizeChoice)choice.SelectedValue!).Factor);
        parts.Add(choice);
        if (!CanChange)
            return;
        if (file.SizeDoubt.Length > 0)
        {
            var keep = new QuietButton("Cỡ đang hiện là đúng", IconKind.Check);
            keep.Click += (_, _) => desk.KeepSize(file.Id);
            parts.Add(keep);
        }
        AddTypedWidth(drawing);
    }

    private void AddTypedWidth(ImportedDrawing drawing)
    {
        var width = new NumberBox("mm", 0.5, 20_000)
        {
            Value = System.Math.Round(drawing.WidthMm, 2),
            AccessibleName = "Bề ngang thật",
        };
        var apply = new QuietButton("Chỉnh");
        apply.Click += (_, _) =>
        {
            if (width.Value is { } wanted && drawing.WidthMm > 0 && System.Math.Abs(wanted - drawing.WidthMm) > 0.005)
                ScaleBy(wanted / drawing.WidthMm);
        };
        parts.Add(Ui.Field("Hoặc gõ bề ngang thật", Ui.Columns(Theme.Gap, [1], width, apply)));
    }

    private void AddLayers(ImportedDrawing drawing)
    {
        parts.Add(Ui.Section("Lớp nét"));
        foreach (var group in drawing.Shapes.Take(MostLayers))
        {
            var use = new ChoiceBox { Enabled = CanChange, Width = 104, AccessibleName = $"Lớp {group.Key} dùng để" };
            use.SetItems(Uses, item => item.Name);
            use.Select(Uses.First(item => item.Use == group.Use));
            use.Picked += (_, _) => UseFor(group.Key, (((PathUse Use, string Name))use.SelectedValue!).Use);
            parts.Add(Ui.Columns(Theme.Gap, [0, 1], new ColorDot(ColorOf(group.Color)), LayerName(group), use));
        }
        if (drawing.Shapes.Count > MostLayers)
            parts.Add(Ui.Muted($"Còn {drawing.Shapes.Count - MostLayers} lớp nữa, chỉnh trong phần mềm vẽ."));
    }

    private static Label LayerName(ShapeGroup group)
    {
        var name = group.Layer.Length > 0 ? $"Lớp {group.Layer}" : "Lớp không tên";
        var label = Ui.Text($"{name}{(group.IsDashed ? ", nét đứt" : "")}\n{Number(group.LengthMm / 1000)} m",
            Theme.Small);
        label.AutoEllipsis = true;
        return label;
    }

    private void AddPages(ImportedDrawing drawing)
    {
        var page = new ChoiceBox { Enabled = CanChange };
        page.SetItems(Enumerable.Range(1, drawing.PageCount), number => $"Trang {number}");
        page.Select(file.Choices.Page);
        page.Picked += (_, _) => Change(choices => choices with { Page = (int)page.SelectedValue! });
        parts.Add(Ui.Field($"File có {drawing.PageCount} trang, đang lấy", page));
    }

    private NoticeList AddNotices(IReadOnlyList<Notice> notices)
    {
        var list = new NoticeList();
        list.Show(notices);
        parts.Add(list);
        return list;
    }

    private void AddButton(string text, IconKind icon, Func<FileChoices, FileChoices> change)
    {
        if (!CanChange)
            return;
        var button = new QuietButton(text, icon);
        button.Click += (_, _) => Change(change);
        parts.Add(button);
    }

    private void ScaleBy(double factor)
    {
        if (factor != 1)
            Change(choices => choices with { Scale = choices.Scale * factor });
    }

    private void UseFor(string layer, PathUse use) => Change(choices => choices with
    {
        Uses = new Dictionary<string, PathUse>(choices.Uses) { [layer] = use },
    });

    private void Change(Func<FileChoices, FileChoices> change) => desk.ChangeReading(file.Id, change);

    private static string Number(double value) => PriceText.Number(value);

    private static Color ColorOf(string color) => color.Length == 7 && color[0] == '#'
        && int.TryParse(color.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb)
            ? Color.FromArgb(0xFF, rgb >> 16 & 0xFF, rgb >> 8 & 0xFF, rgb & 0xFF)
            : Theme.Muted;

    /// <summary>The layer's color in the customer's file, to find it again in the picture there.</summary>
    private sealed class ColorDot : Control
    {
        private readonly Color color;

        public ColorDot(Color color)
        {
            this.color = color;
            Size = new Size(16, 16);
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Painting.Box(e.Graphics, ClientRectangle, color, Theme.FieldBorder, 4);
        }
    }
}
