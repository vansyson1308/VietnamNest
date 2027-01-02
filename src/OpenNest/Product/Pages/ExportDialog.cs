#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Cutting.Export;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Storage;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product.Pages;

/// <summary>What the person chose for the files of one layout.</summary>
internal sealed record CutFileRequest(IReadOnlyList<MachineChoice> Machines, string Folder, bool Overwrite = false,
    bool WithTicket = false);

/// <summary>
/// Which machine cuts each material, and where its files go. After writing them it stays open to say how
/// to open them on the machine.
/// </summary>
internal sealed class ExportDialog : ShopDialog
{
    public const string UntestedNote = "Chưa thử trên máy thật, cắt thử 1 chi tiết trước.";

    private const int MostFilesShown = 8;
    private const int MostNamesAsked = 3;

    private readonly Func<CutFileRequest, Task<ExportResult>> writeFiles;
    private readonly List<MachineRow> rows;
    private readonly TextField folder = new("Thư mục hoặc USB");
    private readonly CheckBox withTicket = new()
    {
        Text = "Kèm phiếu cắt cho thợ đứng máy (PDF)",
        AutoSize = true,
        Checked = true,
    };

    private readonly NoticeList problems = new();
    private readonly TableLayoutPanel choices;
    private readonly TableLayoutPanel result = Ui.Stack(Theme.Space);
    private readonly ShopButton write;
    private bool isWriting;
    private bool isWritten;

    protected internal override string HelpTopic => ShopHelp.Machines;

    /// <param name="writeFiles">Writes the files and records it on the order.</param>
    public ExportDialog(ShopSession session, JobLayout layout, string? orderNumber, string startFolder,
        bool offersTicket, Func<CutFileRequest, Task<ExportResult>> writeFiles) : base("Xuất file cắt", 680)
    {
        this.writeFiles = writeFiles;
        rows = session.DefaultMachines(layout, orderNumber)
            .Select(choice => new MachineRow(choice, session, SheetCount(layout, choice))).ToList();
        folder.Fill(startFolder);
        withTicket.Checked = offersTicket;
        var browse = new QuietButton("Chọn...", IconKind.Folder);
        browse.Click += (_, _) => Browse();
        problems.Show([]);
        List<Control> fields = [Ui.Text("Mỗi vật liệu cắt bằng máy nào?"), Ui.Stack(Theme.Space, [.. rows]),
            Ui.Field("Ghi vào", Ui.Columns(Theme.Gap, [1, 0], folder, browse))];
        if (offersTicket)
            fields.Add(withTicket);
        choices = Ui.Stack(Theme.Space,
            [.. fields, Ui.Text(UntestedNote, Theme.Small, Theme.Warning), problems]);
        result.Visible = false;
        SetContent(Ui.Stack(0, choices, result));
        write = AddConfirm("Xuất file", IconKind.Export);
        AddCancel("Đóng");
    }

    /// <summary>Where the files went, for the next time.</summary>
    public string Folder => folder.Value;

    protected override bool Confirm()
    {
        if (isWritten)
            return true;
        folder.Error = IsFolder(folder.Value) ? null : "Chọn thư mục để ghi file, ví dụ D:\\Cat hoặc USB.";
        if (folder.Error is null && rows.All(row => row.AskRouter(this)))
            Write();
        return false;
    }

    /// <summary>Files half written are worse than a dialog that stays a moment longer.</summary>
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        e.Cancel = isWriting;
        base.OnFormClosing(e);
    }

    private static bool IsFolder(string text) =>
        Path.IsPathFullyQualified(text) && text.IndexOfAny(Path.GetInvalidPathChars()) < 0;

    private static int SheetCount(JobLayout layout, MachineChoice choice) => layout.Plans
        .Where(plan => plan.MaterialId == choice.MaterialId && plan.Color == choice.Color)
        .Sum(plan => plan.Sheets.Count);

    private async void Write()
    {
        if (isWriting)
            return;
        (isWriting, write.Enabled) = (true, false);
        try
        {
            await WriteAsync(new CutFileRequest(rows.Select(row => row.Choice).ToList(), folder.Value,
                WithTicket: withTicket.Checked));
        }
        catch (Exception error) when (error is ShopDataException or IOException or UnauthorizedAccessException)
        {
            Ui.Tell(this, error.Message);
        }
        finally
        {
            (isWriting, write.Enabled) = (false, true);
        }
    }

    private async Task WriteAsync(CutFileRequest request)
    {
        var written = await writeFiles(request);
        if (written.ExistingFiles.Count > 0)
        {
            if (!Ui.Ask(this, $"Thư mục đã có {NamesOf(written.ExistingFiles)}. Ghi đè lên file cũ?", "Ghi đè"))
                return;
            written = await writeFiles(request with { Overwrite = true });
        }
        if (written.Succeeded)
            ShowResult(written);
        else
            problems.Show(written.Notices);
    }

    private static string NamesOf(IReadOnlyList<string> files)
    {
        var names = string.Join(", ", files.Take(MostNamesAsked));
        return files.Count > MostNamesAsked ? $"{names} và {files.Count - MostNamesAsked} file khác" : names;
    }

    private void ShowResult(ExportResult written)
    {
        isWritten = true;
        choices.Visible = false;
        var names = written.Files.Take(MostFilesShown)
            .Select(file => $"{Path.GetFileName(file.Path)}   {file.Title}").ToList();
        if (written.Files.Count > MostFilesShown)
            names.Add($"và {written.Files.Count - MostFilesShown} file nữa");
        var notices = new NoticeList();
        notices.Show([new Notice(NoticeLevel.Warning, UntestedNote), .. written.Notices]);
        var open = new QuietButton("Mở thư mục", IconKind.Folder);
        open.Click += (_, _) => Launcher.Open(this, folder.Value);
        Ui.AddRow(result, Ui.Section($"Đã ghi {written.Files.Count} file"), Theme.Space);
        Ui.AddRow(result, Ui.Text(string.Join(Environment.NewLine, names)), Theme.Space);
        Ui.AddRow(result, open, Theme.Space);
        Ui.AddRow(result, notices);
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

    /// <summary>One material with its machine, and the router's settings when that machine needs them.</summary>
    private sealed class MachineRow : StackGrid
    {
        private readonly ShopSession session;
        private readonly string material;
        private readonly ChoiceBox machine = new() { Hint = "Chọn loại máy" };
        private readonly Label description = Ui.Muted("");
        private readonly CheckBox turns;
        private readonly LinkButton router = new("Dao và tốc độ...", IconKind.Edit);
        private bool isRouterAsked;

        public MachineRow(MachineChoice choice, ShopSession session, int sheets)
        {
            (this.session, Choice) = (session, choice);
            material = SheetColors.NameOf(session.Prices.Material(choice.MaterialId)?.Name ?? choice.MaterialId,
                choice.Color);
            isRouterAsked = choice.Settings.Router is not null;
            turns = new CheckBox
            {
                Text = "Cạnh dài tấm nằm dọc theo trục Y",
                Checked = choice.Settings.LongSideAlongY,
                AutoSize = true,
                Margin = new Padding(0),
                Anchor = AnchorStyles.Left,
            };
            machine.SetItems(MachineFormat.All, format => format.Name);
            machine.Select(MachineFormat.Find(choice.FormatId));
            machine.AccessibleName = $"Máy cắt {material}";
            Fill(6, Ui.Columns(Theme.Gap, [2, 3], Ui.Text($"{material}, {sheets} tấm", Theme.BodyBold), machine),
                description, Ui.Columns(Theme.Gap, [1, 0], turns, router));
            machine.Picked += (_, _) =>
            {
                Choice = Choice with { FormatId = Format?.Id ?? "" };
                ShowFormat();
            };
            turns.CheckedChanged += (_, _) =>
                Choice = Choice with { Settings = Choice.Settings with { LongSideAlongY = turns.Checked } };
            router.Click += (_, _) => EditRouter(this);
            ShowFormat();
        }

        public MachineChoice Choice { get; private set; }

        private MachineFormat? Format => machine.SelectedValue as MachineFormat;

        /// <summary>Asks for the router's settings the first time. False when the person backed out.</summary>
        public bool AskRouter(Control owner) =>
            Format is not { NeedsRouterSettings: true } || isRouterAsked || EditRouter(owner);

        private bool EditRouter(Control owner)
        {
            var settings = Choice.Settings.Router ?? session.StartingRouter(Choice.MaterialId, RouterZero.SheetTop);
            using var dialog = new RouterDialog(material, settings, isRouterAsked);
            if (dialog.ShowDialog(owner.FindForm()) != DialogResult.OK)
                return false;
            Choice = Choice with { Settings = Choice.Settings with { Router = dialog.Settings } };
            isRouterAsked = true;
            return true;
        }

        private void ShowFormat()
        {
            router.Visible = Format is { NeedsRouterSettings: true };
            description.Text = Format?.Description ?? "";
        }
    }
}
