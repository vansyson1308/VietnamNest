#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Cutting.Export;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product.Pages.Laser;

/// <summary>Asks which machine cuts each material and where the files go. The last choices come back.</summary>
internal sealed class ExportDialog : ShopDialog
{
    private readonly TextField folder = new();
    private readonly CheckBox withTicket = new()
    {
        Text = "Kèm phiếu cắt cho thợ đứng máy (PDF)",
        AutoSize = true,
        Checked = true,
    };

    private readonly List<MachineFields> machines;

    protected internal override string HelpTopic => ShopHelp.Machines;

    public ExportDialog(ShopSession session, JobLayout layout, string orderNumber, string folderPath)
        : base("Xuất file cắt", 600)
    {
        machines = session.DefaultMachines(layout, orderNumber)
            .Select(choice => new MachineFields(session, choice, SheetCount(layout, choice.MaterialId))).ToList();
        folder.Fill(folderPath);
        var browse = new QuietButton("Chọn", IconKind.Folder);
        browse.Click += (_, _) => Browse();
        SetContent(Ui.Stack(Theme.Space,
        [
            .. machines.Select(machine => machine.Panel),
            Ui.Field("Lưu vào thư mục hoặc USB", Ui.Columns(Theme.Gap, [1], folder, browse)),
            withTicket,
            Ui.Text("File máy chưa thử trên máy thật. Cắt thử một chi tiết trước khi cắt cả đơn.", Theme.Small,
                Theme.Warning),
        ]));
        AddConfirm("Xuất file", IconKind.Export);
        AddCancel();
    }

    public string Folder => folder.Value;
    public bool WithTicket => withTicket.Checked;
    public IReadOnlyList<MachineChoice> Machines => machines.Select(machine => machine.Choice).ToList();

    protected override bool Confirm()
    {
        folder.Error = IsFolder(folder.Value) ? null : "Chọn một thư mục, ví dụ D:\\Cat hoặc USB.";
        var isReady = machines.Count(machine => !machine.Check()) == 0;
        return folder.Error is null && isReady;
    }

    private static bool IsFolder(string text) =>
        Path.IsPathFullyQualified(text) && text.IndexOfAny(Path.GetInvalidPathChars()) < 0;

    private static int SheetCount(JobLayout layout, string materialId) =>
        layout.Plans.Where(plan => plan.MaterialId == materialId).Sum(plan => plan.Sheets.Count);

    private void Browse()
    {
        using var dialog = new FolderBrowserDialog { SelectedPath = folder.Value, UseDescriptionForTitle = true };
        dialog.Description = "Chọn nơi lưu file cắt";
        if (dialog.ShowDialog(this) == DialogResult.OK)
            folder.Fill(dialog.SelectedPath);
    }

    /// <summary>The choices for one material.</summary>
    private sealed class MachineFields
    {
        private static readonly (RouterZero Zero, string Name)[] Zeros =
            [(RouterZero.SheetTop, "Mặt trên của tấm"), (RouterZero.TableTop, "Mặt bàn máy")];

        private readonly ShopSession session;
        private readonly MachineChoice start;
        private readonly ChoiceBox format = new();
        private readonly ChoiceBox zero = new() { Hint = "Chọn đúng chỗ thợ chạm dao" };
        private readonly NumberBox tool = new("mm", 0.5, 25);
        private readonly Label description = Ui.Muted("");
        private readonly Label zeroError = Ui.Text("Chọn chỗ đặt Z0. Chọn sai thì dao cắm vào bàn.", Theme.Small,
            Theme.Problem);
        private readonly Control router;

        public MachineFields(ShopSession session, MachineChoice choice, int sheets)
        {
            this.session = session;
            start = choice;
            format.SetItems(MachineFormat.All, item => item.Name);
            format.Select(MachineFormat.Find(choice.FormatId));
            format.Picked += (_, _) => ShowFormat();
            zero.SetItems(Zeros, item => item.Name);
            if (choice.Settings.Router is { } known)
                zero.Select(Zeros.First(item => item.Zero == known.Zero));
            tool.Value = choice.Settings.Router?.ToolDiameterMm
                ?? session.StartingRouter(choice.MaterialId, RouterZero.SheetTop).ToolDiameterMm;
            zero.Picked += (_, _) => zeroError.Visible = false;
            router = Ui.Stack(4, Ui.Columns(Theme.Gap, [3, 2], Ui.Field("Z0 của máy đặt ở", zero),
                Ui.Field("Đường kính dao", tool)), zeroError);
            zeroError.Visible = false;
            var name = session.Prices.Material(choice.MaterialId)?.Name ?? choice.MaterialId;
            Panel = Ui.Stack(4, Ui.Field($"{name}, {sheets} tấm: cắt bằng máy nào", format), description, router);
            ShowFormat();
        }

        public Control Panel { get; }

        public MachineChoice Choice => start with
        {
            FormatId = Format?.Id ?? "",
            Settings = start.Settings with { Router = NeedsRouter ? Router() : start.Settings.Router },
        };

        private MachineFormat? Format => format.SelectedValue as MachineFormat;
        private bool NeedsRouter => Format is { NeedsRouterSettings: true };

        public bool Check()
        {
            zeroError.Visible = NeedsRouter && zero.SelectedIndex < 0;
            return Format is not null && !zeroError.Visible && (!NeedsRouter || tool.IsValid);
        }

        private RouterSettings Router()
        {
            var place = (((RouterZero Zero, string Name))zero.SelectedValue!).Zero;
            var settings = start.Settings.Router ?? session.StartingRouter(start.MaterialId, place);
            return settings with { Zero = place, ToolDiameterMm = tool.Value ?? settings.ToolDiameterMm };
        }

        private void ShowFormat()
        {
            description.Text = Format?.Description ?? "Chọn loại máy.";
            router.Visible = NeedsRouter;
        }
    }
}

/// <summary>What was written and what to do at the machine.</summary>
internal sealed class ExportedDialog : ShopDialog
{
    private const int MostFiles = 8;

    protected internal override string HelpTopic => ShopHelp.Machines;

    public ExportedDialog(ExportResult result, string folder) : base("Đã xuất file cắt", 600)
    {
        var names = result.Files.Take(MostFiles)
            .Select(file => $"{Path.GetFileName(file.Path)}   {file.Title}").ToList();
        if (result.Files.Count > MostFiles)
            names.Add($"và {result.Files.Count - MostFiles} file nữa");
        var notices = new NoticeList { Width = 552 };
        notices.Show(result.Notices);
        SetContent(Ui.Stack(Theme.Space, Ui.Text($"{result.Files.Count} file trong {folder}", Theme.BodyBold),
            Ui.Text(string.Join("\n", names)), notices));
        var show = AddConfirm("Mở thư mục", IconKind.Folder);
        show.Click += (_, _) => Launcher.Open(this, folder);
        AddCancel("Đóng");
    }
}
