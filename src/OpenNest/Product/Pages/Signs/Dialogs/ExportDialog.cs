#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Model;
using OpenNest.Product.Pages.Signs.Widgets;
using VietnamNest.Shop.Cutting.Export;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product.Pages.Signs.Dialogs;

/// <summary>
/// Which machine cuts each material, and where its files go. After writing them it stays open to say how
/// to open them on the machine.
/// </summary>
internal sealed class ExportDialog : ShopDialog
{
    public const string UntestedNote = "Chưa thử trên máy thật, cắt thử 1 chi tiết trước.";

    private readonly SignDesk desk;
    private readonly ShopSession session;
    private readonly List<MachineRow> rows;
    private readonly TextField folder = new("Thư mục hoặc USB");
    private readonly NoticeList problems = new();
    private readonly TableLayoutPanel choices;
    private readonly TableLayoutPanel result = Ui.Stack(Theme.Space);
    private readonly ShopButton write;
    private bool isWritten;

    public ExportDialog(SignDesk desk, ShopSession session, string startFolder) : base("Xuất file cắt", 680)
    {
        (this.desk, this.session) = (desk, session);
        rows = session.DefaultMachines(desk.Layout!, desk.Order?.Number)
            .Select(choice => new MachineRow(choice, session, SheetCountOf(choice))).ToList();
        folder.Fill(startFolder);
        var browse = new QuietButton("Chọn...", IconKind.Folder);
        browse.Click += (_, _) => Browse();
        problems.Show([]);
        choices = Ui.Stack(Theme.Space, Ui.Text("Mỗi vật liệu cắt bằng máy nào?"),
            Ui.Stack(Theme.Space, [.. rows]), Ui.Field("Ghi vào", Ui.Columns(Theme.Gap, [1, 0], folder, browse)),
            Ui.Text(UntestedNote, Theme.Small, Theme.Warning), problems);
        result.Visible = false;
        SetContent(Ui.Stack(0, choices, result));
        write = AddConfirm("Xuất file", IconKind.Export);
        AddCancel("Đóng");
    }

    /// <summary>Where the files went, for the next time.</summary>
    public string Folder => folder.Value;

    private int SheetCountOf(MachineChoice choice) => desk.Layout!.Plans
        .Where(plan => plan.MaterialId == choice.MaterialId && plan.Color == choice.Color)
        .Sum(plan => plan.Sheets.Count);

    protected override bool Confirm()
    {
        if (isWritten)
            return true;
        folder.Error = folder.Value.Length == 0 ? "Chọn thư mục để ghi file." : null;
        if (folder.Error is not null || rows.Any(row => !row.AskRouter(this)))
            return false;
        Ui.Try(this, () => Write(overwrite: false));
        return false;
    }

    private void Write(bool overwrite)
    {
        var written = desk.Export(rows.Select(row => row.Choice).ToList(), folder.Value, overwrite);
        if (written.Succeeded)
        {
            ShowResult(written);
            return;
        }
        if (written.ExistingFiles.Count > 0 && !overwrite)
        {
            var names = string.Join(", ", written.ExistingFiles.Take(3));
            var more = written.ExistingFiles.Count > 3 ? $" và {written.ExistingFiles.Count - 3} file khác" : "";
            if (Ui.Ask(this, $"Thư mục đã có {names}{more}. Ghi đè lên file cũ?", "Ghi đè"))
                Write(overwrite: true);
            return;
        }
        problems.Show(written.Notices);
    }

    private void ShowResult(ExportResult written)
    {
        isWritten = true;
        choices.Visible = false;
        var files = Ui.Text(string.Join(Environment.NewLine,
            written.Files.Select(file => $"{Path.GetFileName(file.Path)}   {file.Title}")));
        var notices = new NoticeList();
        notices.Show([new Notice(NoticeLevel.Warning, UntestedNote), .. written.Notices]);
        var open = new QuietButton("Mở thư mục", IconKind.Folder);
        open.Click += (_, _) => Launcher.Open(this, folder.Value);
        Ui.AddRow(result, Ui.Section($"Đã ghi {written.Files.Count} file"), Theme.Space);
        Ui.AddRow(result, files, Theme.Space);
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
        private readonly ChoiceBox machine = new();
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
            Fill(6, Ui.Text($"{material}, {sheets} tấm", Theme.BodyBold), machine,
                Ui.Columns(Theme.Gap, [1, 0], turns, router));
            machine.Picked += (_, _) =>
            {
                Choice = Choice with { FormatId = Format.Id };
                ShowRouter();
            };
            turns.CheckedChanged += (_, _) =>
                Choice = Choice with { Settings = Choice.Settings with { LongSideAlongY = turns.Checked } };
            router.Click += (_, _) => EditRouter(this);
            ShowRouter();
        }

        public MachineChoice Choice { get; private set; }

        private MachineFormat Format => (MachineFormat)machine.SelectedValue!;

        /// <summary>Asks for the router's settings the first time. False when the person backed out.</summary>
        public bool AskRouter(Control owner) =>
            !Format.NeedsRouterSettings || isRouterAsked || EditRouter(owner);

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

        private void ShowRouter()
        {
            router.Visible = Format.NeedsRouterSettings;
            Ui.Tip(machine, Format.Description);
        }
    }
}
