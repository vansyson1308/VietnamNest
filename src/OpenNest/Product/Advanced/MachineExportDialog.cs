#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Dialogs;
using OpenNest.Product.Pages.Signs.Widgets;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Cutting.Export;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Advanced;

/// <summary>
/// Writes a layout made by hand in the nesting window for the machines Vietnamese shops have: which plates,
/// which machine, where to. After writing it stays open to say how to open the files there.
/// </summary>
internal sealed class MachineExportDialog : ShopDialog
{
    private readonly Nest nest;
    private readonly IReadOnlyList<(int Number, Plate Plate)> all;
    private readonly int shown;
    private readonly SegmentBar which = new("Tấm đang mở", "Mọi tấm trong bản xếp");
    private readonly ChoiceBox machine = new() { Hint = "Chọn máy", AccessibleName = "Máy cắt" };
    private readonly Label about = Ui.Muted("");
    private readonly LinkButton router = new("Dao và tốc độ...", IconKind.Edit);
    private readonly CheckBox turns = new()
    {
        Text = "Cạnh dài tấm nằm dọc theo trục Y",
        AutoSize = true,
        Margin = new Padding(0),
    };
    private readonly TextField code = new("Ví dụ: A12");
    private readonly TextField folder = new("Thư mục hoặc USB");
    private readonly NoticeList problems = new();
    private readonly TableLayoutPanel choices;
    private readonly TableLayoutPanel result = Ui.Stack(Theme.Space);
    private readonly ShopButton write;
    private RouterSettings? routerSettings;
    private bool isWritten;

    /// <param name="shown">Index of the plate on screen.</param>
    public MachineExportDialog(Nest nest, int shown, MachineExportChoice last)
        : base("Xuất cho máy ở xưởng", 640)
    {
        this.nest = nest;
        this.shown = shown;
        all = nest.Plates.Select((plate, i) => (i + 1, plate)).ToList();
        machine.SetItems(MachineFormat.All, format => format.Name);
        machine.Select(MachineFormat.Find(last.FormatId));
        turns.Checked = last.LongSideAlongY;
        routerSettings = last.Router is { } known ? WithThickness(known) : null;
        code.Fill(CodeOf(nest.Name));
        code.Input.MaxLength = 4;
        folder.Fill(last.Folder.Length > 0 ? last.Folder : Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), ProductInfo.Name, "Xep tam"));
        problems.Show([]);
        choices = Ui.Stack(Theme.Space, Ui.Field("Xuất tấm nào", which), Ui.Stack(6, Ui.Field("Cắt bằng máy nào",
            machine), about, Ui.Columns(Theme.Gap, [1, 0], turns, router)), FileFields(),
            Ui.Text(ExportDialog.UntestedNote, Theme.Small, Theme.Warning), problems);
        result.Visible = false;
        SetContent(Ui.Stack(0, choices, result));
        write = AddConfirm("Xuất file", IconKind.Export);
        AddCancel("Đóng");
        machine.Picked += (_, _) => ShowMachine();
        router.Click += (_, _) => EditRouter();
        ShowMachine();
    }

    private MachineFormat? Format => machine.SelectedValue as MachineFormat;

    /// <summary>What to offer next time.</summary>
    public MachineExportChoice Choice => new()
    {
        FormatId = Format?.Id ?? "",
        LongSideAlongY = turns.Checked,
        Folder = folder.Value,
        Router = routerSettings,
    };

    /// <summary>The files written, for tests.</summary>
    internal IReadOnlyList<ExportedFile> Written { get; private set; } = [];

    /// <summary>Presses the main button.</summary>
    internal void Press() => write.PerformClick();

    internal void Use(MachineFormat format, string folderPath, RouterSettings? settings, bool everyPlate)
    {
        which.SelectedIndex = everyPlate ? 1 : 0;
        machine.Select(format);
        routerSettings = settings;
        folder.Fill(folderPath);
        ShowMachine();
    }

    internal IReadOnlyList<Notice> Shown => problems.Notices;

    protected override bool Confirm()
    {
        if (isWritten)
            return true;
        folder.Error = WindowsShell.IsFolder(folder.Value) ? null : "Chọn một thư mục, ví dụ D:\\Cat hoặc USB.";
        if (Format is not { } format)
        {
            problems.Show([new Notice(NoticeLevel.Problem, "Chọn máy sẽ cắt trước.")]);
            return false;
        }
        if (folder.Error is null && (!format.NeedsRouterSettings || routerSettings is not null || EditRouter()))
            Write(format, overwrite: false);
        return false;
    }

    private Control FileFields()
    {
        var browse = new QuietButton("Chọn...", IconKind.Folder);
        browse.Click += (_, _) => Browse();
        code.Width = 120;
        return Ui.Columns(Theme.Space, [0, 1], Ui.Field("Tên file bắt đầu", code),
            Ui.Field("Ghi vào", Ui.Columns(Theme.Gap, [1, 0], folder, browse)));
    }

    private void Write(MachineFormat format, bool overwrite)
    {
        var sheets = HandLayout.Read(nest, which.SelectedIndex == 0 ? [all[shown]] : all);
        if (!sheets.CanExport)
        {
            problems.Show(sheets.Notices);
            return;
        }
        var settings = new ExportSettings
        {
            FileCode = code.Value,
            LongSideAlongY = turns.Checked,
            Router = format.NeedsRouterSettings ? routerSettings : null,
            Overwrite = overwrite,
        };
        var written = CutExporter.ExportSheets(sheets.Sheets, format, settings, folder.Value);
        if (written.Succeeded)
            ShowResult(written, sheets.Notices);
        else if (written.ExistingFiles.Count == 0 || overwrite)
            problems.Show(written.Notices);
        else if (Ui.Ask(this, string.Join("\n", written.Notices.Select(notice => notice.Text)), "Ghi đè"))
            Write(format, overwrite: true);
    }

    private void ShowResult(ExportResult written, IReadOnlyList<Notice> notices)
    {
        isWritten = true;
        Written = written.Files;
        choices.Visible = false;
        var list = new NoticeList();
        list.Show([.. notices, .. written.Notices]);
        var open = new QuietButton("Mở thư mục", IconKind.Folder);
        open.Click += (_, _) => Launcher.Open(this, folder.Value);
        Ui.AddRow(result, Ui.Section($"Đã ghi {written.Files.Count} file"), Theme.Space);
        Ui.AddRow(result, Ui.Text(FileListText.Of(written.Files)), Theme.Space);
        Ui.AddRow(result, open, Theme.Space);
        Ui.AddRow(result, list);
        result.Visible = true;
        write.Text = "Xong";
        write.Icon = IconKind.Check;
    }

    private void Browse()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Chọn USB hoặc thư mục để ghi file cắt",
            UseDescriptionForTitle = true,
            SelectedPath = Directory.Exists(folder.Value) ? folder.Value : "",
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            folder.Fill(dialog.SelectedPath);
    }

    private void ShowMachine()
    {
        about.Text = Format?.Description ?? "Chọn máy để app ghi đúng loại file máy đó đọc.";
        router.Visible = Format is { NeedsRouterSettings: true };
    }

    private bool EditRouter()
    {
        var material = nest.Material?.Name is { Length: > 0 } name ? name : "tấm này";
        using var dialog = new RouterDialog(material, routerSettings ?? HandLayout.StartingRouter(nest),
            routerSettings is not null);
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return false;
        routerSettings = dialog.Settings;
        return true;
    }

    /// <summary>The bit and speeds of last time on today's sheet.</summary>
    private RouterSettings WithThickness(RouterSettings known) =>
        nest.Thickness > 0 ? known with { ThicknessMm = HandLayout.StartingRouter(nest).ThicknessMm } : known;

    /// <summary>The end of a nest's name tells it from the others: "N26-0012" gives "0012".</summary>
    private static string CodeOf(string name)
    {
        var plain = string.Concat(PlainText.Of(name).Where(char.IsAsciiLetterOrDigit)).ToUpperInvariant();
        return plain.Length > 4 ? plain[^4..] : plain;
    }
}
