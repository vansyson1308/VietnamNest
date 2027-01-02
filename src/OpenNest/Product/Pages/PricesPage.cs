#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages;

/// <summary>Every price the shop works with, edited in place beside an example of what it does to a job.</summary>
internal sealed class PricesPage : ShopPage
{
    private const int ExampleWidth = 300;
    private const int NarrowExampleWidth = 260;
    private const int NarrowBelow = 1000;
    private const int WaitWhileTyping = 250;

    private readonly PriceEditor editor;
    private readonly PriceExample example;
    private readonly BackgroundRead exampleRead;
    private readonly BackgroundRead work;
    private readonly Timer typing = new() { Interval = WaitWhileTyping };

    private readonly PrimaryButton save = new("Lưu bảng giá", IconKind.Save)
    {
        Margin = new Padding(0),
        Enabled = false
    };
    private readonly Card sample = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    private readonly TabStrip tabs = new();
    private readonly TabStrip customers = new();
    private readonly TextField search = new("Tìm trong bảng") { Icon = IconKind.Search };
    private readonly QuietButton add = new("Thêm dòng", IconKind.Add);
    private readonly QuietButton remove = new("Xoá dòng", IconKind.Trash);
    private readonly Label hint = Ui.Muted("");
    private readonly Label problem = Ui.Text("", Theme.Small, Theme.Problem);
    private readonly ShopGrid grid = new();
    private readonly ChoiceBox kind = new();
    private readonly Label exampleTitle = Ui.Text("", Theme.BodyBold);
    private readonly AmountRows amounts = new();
    private readonly LayoutGrid page = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
    private bool isFilling;

    public PricesPage(IShopHost host) : base(host, "Bảng giá")
    {
        editor = new PriceEditor(Session.Prices);
        example = new PriceExample(Session);
        exampleRead = NewRead();
        work = NewRead();
        BuildActions();
        Arrange();
        Connect();
    }

    public override void OnShown()
    {
        if (!editor.IsDirty && !ReferenceEquals(editor.Saved, Session.Prices))
            editor.Accept(Session.Prices);
        ShowTable();
        ShowState();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (page is { ColumnStyles.Count: 2 })
            page.ColumnStyles[1].Width = (Width < NarrowBelow ? NarrowExampleWidth : ExampleWidth) + Theme.Space;
    }

    public override bool CanLeave()
    {
        EndEdit();
        if (!editor.IsDirty)
            return true;
        var answer = Ui.AskToSave(this, "Bảng giá đã sửa nhưng chưa lưu. Lưu trước khi chuyển trang?");
        return Resolve(answer);
    }

    public override bool CanClose()
    {
        EndEdit();
        return !editor.IsDirty || Resolve(Ui.AskToSave(this, "Bảng giá đã sửa nhưng chưa lưu. Lưu trước khi đóng?"));
    }

    public override bool HandleShortcut(Keys keys)
    {
        switch (keys)
        {
            case Keys.Control | Keys.S:
                EndEdit();
                Save(editor.Draft.IsSample);
                return true;
            case Keys.Control | Keys.Z when !grid.IsCurrentCellInEditMode && !search.Input.Focused:
                editor.Undo();
                ShowTable();
                ShowState();
                return true;
            case Keys.Control | Keys.F:
                search.Input.Focus();
                return true;
            default:
                return false;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            typing.Dispose();
        base.Dispose(disposing);
    }

    private void BuildActions()
    {
        var import = new QuietButton("Nhập từ Excel", IconKind.Import);
        import.Click += (_, _) => Import();
        var export = new QuietButton("Xuất ra Excel", IconKind.Export);
        export.Click += (_, _) => Export();
        save.Click += (_, _) =>
        {
            EndEdit();
            Save(editor.Draft.IsSample);
        };
        Actions.Controls.AddRange([import, export, save]);
    }

    private void Arrange()
    {
        tabs.SetNames(PriceSheets.Tabs.Select(tab => tab.Name));
        customers.SetNames(["Bán khách lẻ", "Bán thợ"]);
        var tools = Ui.Columns(Theme.Gap, [1, 0, 0, 0], search, customers, add, remove);
        var top = Ui.Stack(Theme.Space - 4, tabs, tools, hint);
        top.Dock = DockStyle.Top;
        top.Padding = new Padding(0, 0, 0, Theme.Gap);
        problem.Visible = false;
        problem.Dock = DockStyle.Bottom;
        problem.Padding = new Padding(0, Theme.Gap, 0, 0);
        SetUpGrid();
        var table = new Card { Dock = DockStyle.Fill, Margin = new Padding(0) };
        table.Controls.Add(grid);
        table.Controls.Add(problem);
        table.Controls.Add(top);
        top.TabIndex = 0;
        grid.TabIndex = 1;

        ShowSampleBanner();
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ExampleWidth + Theme.Space));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        sample.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        page.Controls.Add(sample, 0, 0);
        page.SetColumnSpan(sample, 2);
        page.Controls.Add(table, 0, 1);
        page.Controls.Add(ExampleCard(), 1, 1);
        Body.Controls.Add(page);
    }

    private void SetUpGrid()
    {
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = false;
        grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        grid.RowTemplate.Height = 34;
        grid.EmptyText = "Không có dòng nào khớp.";
    }

    private void ShowSampleBanner()
    {
        sample.Fill = Theme.WarningSoft;
        sample.Border = Color.FromArgb(0xF0, 0xCF, 0xAE);
        var confirm = new QuietButton("Đây là giá của xưởng", IconKind.Check);
        confirm.Click += (_, _) => ConfirmOwnPrices();
        var row = Ui.Columns(Theme.Space, [1, 0],
            Ui.Text("Đang dùng giá mẫu lấy từ thị trường. Sửa cho đúng giá xưởng rồi bấm nút bên phải, "
                + "báo giá sẽ không còn ghi \"giá mẫu\"."), confirm);
        row.Dock = DockStyle.Top;
        sample.Controls.Add(row);
    }

    private Card ExampleCard()
    {
        kind.SetItems(SignConstructions.Defaults(), item => item.Name);
        kind.SelectedIndex = 0;
        kind.AccessibleName = "Kiểu chữ của biển thử";
        var content = Ui.Stack(Theme.Space, Ui.Section("Tính thử"), exampleTitle, kind, amounts,
            Ui.Muted("Số thay đổi ngay khi sửa bảng bên trái. Chưa lưu thì đơn hàng vẫn dùng giá cũ."));
        content.Dock = DockStyle.Top;
        var card = new Card { Dock = DockStyle.Fill, Margin = new Padding(Theme.Space, 0, 0, 0) };
        card.Controls.Add(content);
        return card;
    }

    private void Connect()
    {
        tabs.Picked += (_, _) => SwitchTable(() => editor.Tab = PriceSheets.Tabs[tabs.SelectedIndex].Tab);
        customers.Picked += (_, _) => SwitchTable(() =>
            editor.Customer = customers.SelectedIndex == 1 ? CustomerKind.Trade : CustomerKind.Retail);
        search.ValueChanged += (_, _) => FillRows(null);
        kind.Picked += (_, _) => ShowExample();
        add.Click += (_, _) => ShowAddMenu();
        remove.Click += (_, _) => RemoveRow();
        grid.CellEndEdit += (_, e) => TakeTyped(e.RowIndex, e.ColumnIndex);
        grid.CurrentCellChanged += (_, _) => FollowRow();
        typing.Tick += (_, _) =>
        {
            typing.Stop();
            ShowExample();
        };
        Privacy.Changed += PrivacyChanged;
        Disposed += (_, _) => Privacy.Changed -= PrivacyChanged;
    }

    private void PrivacyChanged(object? sender, EventArgs e) => ShowExample();

    private void SwitchTable(Action change)
    {
        EndEdit();
        change();
        search.Fill("");
        ShowTable();
    }

    private void EndEdit()
    {
        if (grid.IsCurrentCellInEditMode)
            grid.EndEdit();
    }

    /// <summary>Makes the columns of the open tab and fills them.</summary>
    private void ShowTable()
    {
        isFilling = true;
        grid.Rows.Clear();
        grid.Columns.Clear();
        for (var i = 0; i < editor.Sheet.Columns.Count; i++)
        {
            var column = editor.Sheet.Columns[i];
            grid.AddText($"column{i}", column.Header, column.Width, column.Fill, column.IsRight);
        }
        isFilling = false;
        hint.Text = editor.Sheet.Hint;
        customers.Visible = editor.Tab == PriceTab.Signs;
        add.Visible = remove.Visible = editor.Sheet.Additions.Count > 0;
        ShowProblem(null);
        FillRows(null);
        ShowExample();
    }

    private void FillRows(string? selectedId)
    {
        isFilling = true;
        grid.Rows.Clear();
        foreach (var line in editor.Find(search.Value))
        {
            var row = grid.AddRow(line, [.. line.Cells.Select(cell => cell.Text)]);
            for (var i = 0; i < line.Cells.Count; i++)
                ShowCell(row.Cells[i], line, i);
        }
        isFilling = false;
        var selected = grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(row => ((PriceLine)row.Tag!).Id == selectedId);
        if (selected is not null)
            grid.CurrentCell = selected.Cells[FirstEditable((PriceLine)selected.Tag!)];
        FollowRow();
    }

    private static int FirstEditable(PriceLine line) =>
        System.Math.Max(0, line.Cells.ToList().FindIndex(cell => cell.IsEditable));

    private static void ShowCell(DataGridViewCell shown, PriceLine line, int column)
    {
        var cell = line.Cells[column];
        shown.Value = cell.Text;
        shown.ReadOnly = !cell.IsEditable;
        shown.Style.ForeColor = shown.Style.SelectionForeColor = cell.IsEditable || line.IsHeading ? Theme.Text
            : Theme.Muted;
        if (line.IsHeading)
            shown.Style.BackColor = Theme.Page;
        else if (cell.IsGuess)
            shown.Style.BackColor = Theme.WarningSoft;
        else
            shown.Style.BackColor = Color.Empty;
        if (line.IsHeading && column == 0)
            shown.Style.Font = Theme.BodyBold;
    }

    /// <summary>Takes what was typed in a cell. A text that makes no sense leaves the old price and says why.</summary>
    private void TakeTyped(int rowIndex, int columnIndex)
    {
        var row = grid.Rows[rowIndex];
        var line = (PriceLine)row.Tag!;
        var typed = row.Cells[columnIndex].Value as string ?? "";
        var wrong = editor.Type(line.Id, columnIndex, typed);
        ShowProblem(wrong is null ? null : $"\"{typed}\": {wrong} Vẫn giữ giá cũ.");
        RefreshRows();
        ShowState();
    }

    /// <summary>Shows changed numbers without touching rows, which a table in the middle of an edit forbids.</summary>
    private void RefreshRows()
    {
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (editor.Line(((PriceLine)row.Tag!).Id) is not { } line)
                continue;
            row.Tag = line;
            for (var i = 0; i < line.Cells.Count; i++)
                ShowCell(row.Cells[i], line, i);
        }
        typing.Stop();
        typing.Start();
    }

    private void ShowProblem(string? text)
    {
        problem.Text = text ?? "";
        problem.Visible = text is not null;
    }

    private void ShowState()
    {
        save.Enabled = editor.IsDirty;
        sample.Visible = editor.Draft.IsSample;
    }

    private PriceLine? CurrentLine => grid.CurrentRow?.Tag as PriceLine;

    private void FollowRow()
    {
        if (isFilling)
            return;
        remove.Enabled = CurrentLine?.Remove is not null;
        if (editor.Tab != PriceTab.Signs || CurrentLine is not { } line)
            return;
        var construction = line.Id.Split('/')[0];
        var at = SignConstructions.Defaults().ToList().FindIndex(item => item.Id == construction);
        if (at < 0 || at == kind.SelectedIndex)
            return;
        kind.SelectedIndex = at;
        ShowExample();
    }

    private void ShowAddMenu()
    {
        var menu = new ShopMenu();
        var lineId = CurrentLine?.Id ?? "";
        if (editor.Tab == PriceTab.Sheets)
            menu.Add("Loại tấm mới...", AddMaterial);
        foreach (var addition in editor.Sheet.Additions)
        {
            if (addition.ForLine is null || lineId.StartsWith(addition.ForLine, StringComparison.Ordinal))
                menu.Add(addition.Name, () => ShowAdded(editor.Add(addition)));
        }
        menu.ShowUnder(add);
    }

    private void AddMaterial()
    {
        using var dialog = new AddMaterialDialog();
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        var (book, lineId) = PriceSheets.AddMaterial(editor.Draft, dialog.MaterialName, dialog.Family,
            dialog.ThicknessMm,
            dialog.SheetSize, dialog.PricePerKg);
        editor.Change(book);
        ShowAdded(lineId);
    }

    private void ShowAdded(string lineId)
    {
        search.Fill("");
        FillRows(lineId);
        ShowState();
        grid.Focus();
    }

    private void RemoveRow()
    {
        EndEdit();
        if (CurrentLine is not { Remove: not null } line)
            return;
        editor.Remove(line);
        FillRows(null);
        ShowState();
        ShowExample();
        var after = editor.Draft;
        Host.Toast("Đã xoá một dòng. Chưa lưu.", "Hoàn tác", () =>
        {
            // Something typed since would be undone in its place.
            if (!ReferenceEquals(editor.Draft, after))
                return;
            editor.Undo();
            FillRows(line.Id);
            ShowState();
        });
    }

    private void ShowExample()
    {
        var book = editor.Draft;
        var isCutting = editor.Tab == PriceTab.Cutting;
        kind.Visible = !isCutting;
        exampleTitle.Text = isCutting ? PriceExample.CuttingTitle : PriceExample.SignTitle;
        var construction = ((SignConstruction)kind.SelectedValue!).Id;
        var customer = editor.Customer;
        var hidesCosts = Privacy.HidesCosts;
        exampleRead.Start(() => isCutting ? example.ForCutting(book) : example.ForSign(book, construction, customer),
            rows => amounts.Show(hidesCosts ? rows.Where(row => row.Text != PriceExample.CostName) : rows));
    }

    private bool Resolve(DialogResult answer)
    {
        if (answer == DialogResult.Cancel)
            return false;
        if (answer == DialogResult.OK)
            return SaveNow(editor.Draft.IsSample);
        editor.Accept(editor.Saved);
        ShowTable();
        ShowState();
        return true;
    }

    private bool SaveNow(bool isSample) => Ui.Try(this, () =>
    {
        Session.SavePrices(editor.Draft, isSample);
        editor.Accept(Session.Prices);
        RefreshRows();
        ShowState();
    });

    private void Save(bool isSample)
    {
        if (SaveNow(isSample))
            Host.Toast("Đã lưu bảng giá. Đơn mới dùng giá này, đơn cũ giữ giá đã báo.");
    }

    private void ConfirmOwnPrices()
    {
        EndEdit();
        if (Ui.Ask(this, "Đã xem giá tấm, công thợ và giá bán, tất cả là giá của xưởng? "
            + "Từ giờ báo giá không còn dòng \"giá mẫu\".", "Đúng, lưu lại"))
        {
            Save(isSample: false);
        }
    }

    private void Export()
    {
        EndEdit();
        using var dialog = new SaveFileDialog
        {
            Filter = "Excel (*.xlsx)|*.xlsx",
            FileName = $"Bảng giá {DateTime.Today:dd-MM-yyyy}.xlsx",
            Title = "Xuất bảng giá",
        };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        var (book, path) = (editor.Draft, dialog.FileName);
        work.Start(() =>
        {
            PriceBookExcel.Export(book, path);
            return path;
        }, done => Host.Toast($"Đã xuất {Path.GetFileName(done)}", "Mở file", () => Launcher.Open(this, done)));
    }

    private void Import()
    {
        using var dialog = new OpenFileDialog { Filter = "Excel (*.xlsx)|*.xlsx", Title = "Nhập bảng giá" };
        if (dialog.ShowDialog(FindForm()) == DialogResult.OK)
            Import(dialog.FileName);
    }

    /// <summary>Reads a file this page exported. It becomes the draft; nothing is saved yet.</summary>
    internal void Import(string path) => work.Start(() => PriceBookExcel.Import(path), read =>
    {
        if (read.Book is null)
        {
            Ui.Tell(this, ProblemsOf(read.Problems));
            return;
        }
        // Read back from Excel, sample prices are still samples until the shop says otherwise.
        editor.Change(read.Book with { IsSample = editor.Draft.IsSample });
        ShowTable();
        ShowState();
        Host.Toast("Đã đọc bảng giá từ Excel. Xem lại rồi bấm Lưu bảng giá.");
    });

    private static string ProblemsOf(IReadOnlyList<ImportProblem> problems)
    {
        const int most = 8;
        var lines = problems.Take(most).Select(item => item.Message);
        var more = problems.Count > most ? $"\n\nvà {problems.Count - most} chỗ khác." : "";
        return $"Chưa nhập được. Sửa các ô sau trong Excel rồi nhập lại:\n\n{string.Join("\n", lines)}{more}";
    }
}
