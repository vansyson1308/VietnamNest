#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Cutting.Export;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Storage;

namespace OpenNest.Product.Pages;

/// <summary>What goes on top of every quote, the machine for each material, and copies of all data.</summary>
internal sealed class ShopInfoPage : ShopPage
{
    private const string UsualTerms = "Báo giá có hiệu lực 15 ngày.\n"
        + "Đặt cọc 50% khi chốt mẫu, phần còn lại thanh toán khi giao.\nBảo hành LED và nguồn 12 tháng.";

    /// <summary>Materials that go to the same machine in nearly every shop.</summary>
    private static readonly (string Name, MaterialFamily[] Families)[] Groups =
    [
        ("Mica", [MaterialFamily.Acrylic, MaterialFamily.AcrylicMirror]),
        ("Formex", [MaterialFamily.Formex]),
        ("Alu", [MaterialFamily.AluComposite]),
        ("Kim loại", [MaterialFamily.Steel, MaterialFamily.Stainless, MaterialFamily.StainlessMirror,
            MaterialFamily.Galvanized, MaterialFamily.Aluminium]),
        ("Gỗ, MDF", [MaterialFamily.Wood]),
    ];

    private static readonly (string Name, int? Percent)[] Taxes =
        [("Không tách thuế", null), ("0%", 0), ("8%", 8), ("10%", 10)];

    private readonly BackgroundRead read;
    private readonly BackgroundRead work;
    private readonly PrimaryButton save = new("Lưu thông tin", IconKind.Save)
    {
        Margin = new Padding(0),
        Enabled = false
    };
    private readonly TextField name = new("Ví dụ: Quảng cáo Minh Anh");
    private readonly TextField address = new("Số nhà, đường, phường, tỉnh");
    private readonly TextField phone = new();
    private readonly TextField email = new();
    private readonly TextField taxCode = new();
    private readonly TextField payment = new("Ngân hàng, số tài khoản, chủ tài khoản", 2);
    private readonly TextField terms = new("Hiệu lực báo giá, đặt cọc, bảo hành", 3);
    private readonly ChoiceBox vat = new() { Width = 170 };
    private readonly LogoBox logo = new();
    private readonly QuietButton clearLogo = new("Bỏ logo");
    private readonly List<ChoiceBox> machines = [];

    private ShopProfile saved = new();
    private string? logoPath;

    public ShopInfoPage(IShopHost host) : base(host, "Thông tin xưởng")
    {
        read = NewRead();
        work = NewRead();
        save.Click += (_, _) => Save();
        Actions.Controls.Add(save);
        vat.SetItems(Taxes, tax => tax.Name);
        vat.Picked += (_, _) => ShowState();
        foreach (var field in Fields)
            field.ValueChanged += (_, _) => ShowState();
        Arrange();
    }

    private IEnumerable<TextField> Fields => [name, address, phone, email, taxCode, payment, terms];

    private int? Vat => (((string, int?)?)vat.SelectedValue)?.Item2;

    private bool IsDirty => Typed() != saved || Vat != Session.Prices.VatPercent;

    public override void OnShown()
    {
        ShowMachines();
        if (!IsLoading && !save.Enabled)
            read.Start(() => Session.Profiles.Load(), ShowProfile);
    }

    public override bool CanLeave() => !save.Enabled
        || Resolve(Ui.AskToSave(this, "Thông tin xưởng đã sửa nhưng chưa lưu. Lưu trước khi chuyển trang?"));

    public override bool CanClose() => !save.Enabled
        || Resolve(Ui.AskToSave(this, "Thông tin xưởng đã sửa nhưng chưa lưu. Lưu trước khi đóng?"));

    public override bool HandleShortcut(Keys keys)
    {
        if (keys != (Keys.Control | Keys.S))
            return false;
        Save();
        return true;
    }

    private void Arrange()
    {
        var left = new LayoutGrid { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.Controls.Add(Scrolled(ProfileForm(), new Padding(0, 0, Theme.Space, 0)), 0, 0);
        left.Controls.Add(RightSide(), 1, 0);
        Body.Controls.Add(left);
    }

    private static Card Scrolled(Control content, Padding margin)
    {
        content.Dock = DockStyle.Top;
        var inside = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        inside.Controls.Add(content);
        var card = new Card { Dock = DockStyle.Fill, Margin = margin };
        card.Controls.Add(inside);
        return card;
    }

    private Control ProfileForm()
    {
        var sample = new LinkButton("Dùng câu mẫu") { Margin = new Padding(0) };
        sample.Click += (_, _) =>
        {
            terms.Fill(UsualTerms);
            ShowState();
        };
        var pick = new QuietButton("Chọn logo", IconKind.Folder);
        pick.Click += (_, _) => PickLogo();
        clearLogo.Click += (_, _) => ShowLogo(null, true);
        var gap = Theme.Gap + 4;
        return Ui.Stack(gap,
            Ui.Section("In lên báo giá và phiếu"),
            Ui.Field("Tên xưởng", name),
            Ui.Field("Địa chỉ", address),
            Ui.Columns(gap, [3, 4, 3], Ui.Field("Điện thoại, Zalo", phone), Ui.Field("Email", email),
                Ui.Field("Mã số thuế", taxCode)),
            Ui.Field("Thông tin chuyển khoản", payment),
            Ui.Stack(4, Ui.Columns(0, [1, 0], Ui.Muted("Điều kiện ghi cuối báo giá"), sample), terms),
            Ui.Columns(Theme.Space, [0, 0, 1], logo, Ui.Stack(Theme.Gap, pick, clearLogo),
                Ui.Field("Thuế GTGT trên báo giá", vat)));
    }

    private Control RightSide()
    {
        var rows = new List<Control>
        {
            Ui.Section("Máy cắt từng loại vật liệu"),
            Ui.Muted("File cắt ra đúng dạng máy này đọc. Lúc xuất vẫn đổi được."),
        };
        foreach (var group in Groups)
        {
            var choice = new ChoiceBox { AccessibleName = $"Máy cắt {group.Name}" };
            choice.SetItems(MachineFormat.All, format => format.Name);
            choice.Picked += (_, _) => SetMachine(group.Families, (MachineFormat)choice.SelectedValue!);
            machines.Add(choice);
            var label = Ui.Text(group.Name);
            label.MinimumSize = new Size(86, 0);
            rows.Add(Ui.Columns(Theme.Gap, [0, 1], label, choice));
        }
        var top = new Card { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top };
        var stack = Ui.Stack(Theme.Gap, [.. rows]);
        stack.Dock = DockStyle.Top;
        top.Controls.Add(stack);
        var side = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0), AutoScroll = true };
        var backup = BackupCard();
        side.Controls.Add(backup);
        side.Controls.Add(new Panel { Dock = DockStyle.Top, Height = Theme.Space });
        side.Controls.Add(top);
        top.TabIndex = 0;
        backup.TabIndex = 1;
        return side;
    }

    private Card BackupCard()
    {
        var create = new QuietButton("Sao lưu ra file", IconKind.Save);
        create.Click += (_, _) => Backup();
        var restore = new QuietButton("Khôi phục", IconKind.Undo);
        restore.Click += (_, _) => Restore();
        var folder = new LinkButton("Mở thư mục dữ liệu", IconKind.Folder);
        folder.Click += (_, _) => Launcher.Open(this, Session.Folder.Root);
        var content = Ui.Stack(Theme.Gap + 4, Ui.Section("Sao lưu"),
            Ui.Text("Một file gồm mọi đơn, bảng giá và kho tấm thừa. Nên làm mỗi tuần và chép sang USB.",
                Theme.Small, Theme.Muted),
            Ui.Row(Theme.Gap, create, restore), folder);
        content.Dock = DockStyle.Top;
        var card = new Card { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top };
        card.Controls.Add(content);
        return card;
    }

    private void ShowProfile(Loaded<ShopProfile> loaded)
    {
        if (loaded.Problem is { } problem)
            Ui.Tell(this, problem.Text);
        saved = loaded.Value;
        name.Fill(saved.Name);
        address.Fill(saved.Address);
        phone.Fill(saved.Phone);
        email.Fill(saved.Email);
        taxCode.Fill(saved.TaxCode);
        payment.Fill(saved.PaymentNote);
        terms.Fill(saved.QuoteTerms);
        vat.SelectedIndex = System.Math.Max(0,
            Taxes.ToList().FindIndex(tax => tax.Percent == Session.Prices.VatPercent));
        ShowLogo(saved.LogoPath, false);
    }

    private ShopProfile Typed() => saved with
    {
        Name = name.Value,
        Address = address.Value,
        Phone = phone.Value,
        Email = email.Value,
        TaxCode = taxCode.Value,
        PaymentNote = payment.Value,
        QuoteTerms = terms.Value,
        LogoPath = logoPath,
    };

    private void ShowState() => save.Enabled = IsDirty;

    private void PickLogo()
    {
        using var dialog = new OpenFileDialog { Filter = "Ảnh PNG, JPG|*.png;*.jpg;*.jpeg", Title = "Chọn logo" };
        if (dialog.ShowDialog(FindForm()) == DialogResult.OK)
            work.Start(() => Session.Profiles.ImportLogo(dialog.FileName), path => ShowLogo(path, true));
    }

    private void ShowLogo(string? path, bool isChange)
    {
        logoPath = path;
        logo.ShowFile(path);
        clearLogo.Visible = path is { Length: > 0 };
        if (isChange && path is not null)
            save.Enabled = true;
        else
            ShowState();
    }

    private void Save()
    {
        if (SaveNow())
            Host.Toast("Đã lưu thông tin xưởng.");
    }

    private bool SaveNow() => Ui.Try(this, () =>
    {
        var typed = Typed();
        Session.Profiles.Save(typed);
        saved = typed;
        if (Vat != Session.Prices.VatPercent)
            Session.SavePrices(Session.Prices with { VatPercent = Vat }, Session.Prices.IsSample);
        save.Enabled = false;
    });

    private bool Resolve(DialogResult answer)
    {
        if (answer == DialogResult.Cancel)
            return false;
        if (answer == DialogResult.OK)
            return SaveNow();
        ShowProfile(new Loaded<ShopProfile>(saved, null));
        save.Enabled = false;
        return true;
    }

    private void ShowMachines()
    {
        for (var i = 0; i < Groups.Length; i++)
        {
            var format = MachineFormat.Find(Session.UsualFormatOf(Groups[i].Families[0]));
            machines[i].Select(format);
            Ui.Tip(machines[i], format?.Description ?? "");
        }
    }

    private void SetMachine(IReadOnlyList<MaterialFamily> families, MachineFormat format)
    {
        var done = Ui.Try(this, () =>
        {
            foreach (var family in families)
                Session.SetUsualFormat(family, format.Id);
        });
        if (done)
            Host.Toast($"Từ giờ xuất {format.Name}. Cắt thử 1 chi tiết trước khi cắt cả tấm.");
        ShowMachines();
    }

    private void Backup()
    {
        using var dialog = new SaveFileDialog
        {
            Filter = "File sao lưu (*.zip)|*.zip",
            FileName = $"VietnamNest sao lưu {DateTime.Now:yyyy-MM-dd}.zip",
            Title = "Sao lưu dữ liệu xưởng",
        };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        var path = dialog.FileName;
        work.Start(() => Session.Backups.Create(path), info => Host.Toast(
            $"Đã sao lưu {info.OrderCount} đơn vào {Path.GetFileName(path)}", "Mở thư mục",
            () => Launcher.Open(this, Path.GetDirectoryName(path)!)));
    }

    private void Restore()
    {
        using var dialog = new OpenFileDialog { Filter = "File sao lưu (*.zip)|*.zip", Title = "Chọn file sao lưu" };
        if (dialog.ShowDialog(FindForm()) == DialogResult.OK)
            Restore(dialog.FileName);
    }

    /// <summary>Checks the file first, says what is in it, and replaces everything only after a yes.</summary>
    internal void Restore(string path) => work.Start(() => Session.Backups.Check(path), info =>
    {
        if (!Ui.Ask(this, $"File sao lưu ngày {info.CreatedAt:dd/MM/yyyy HH:mm}, {info.OrderCount} đơn. "
            + "Thay toàn bộ dữ liệu hiện tại bằng file này? Dữ liệu hiện tại được cất lại trước.", "Khôi phục"))
        {
            return;
        }
        work.Start(() =>
        {
            Session.Backups.Restore(path);
            Session.ReloadPrices();
            return Session.Profiles.Load();
        }, loaded =>
        {
            ShowProfile(loaded);
            save.Enabled = false;
            ShowMachines();
            Host.Toast("Đã khôi phục dữ liệu xưởng.");
        });
    });
}

/// <summary>Shows the logo whole in a small frame.</summary>
internal sealed class LogoBox : Control
{
    private Bitmap? picture;

    public LogoBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer,
            true);
        Size = new Size(150, 80);
        AccessibleName = "Logo xưởng";
    }

    public void ShowFile(string? path)
    {
        picture?.Dispose();
        picture = Read(path);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Painting.Behind(this));
        Painting.Box(e.Graphics, ClientRectangle, Theme.Page, Theme.Border);
        if (picture is null)
        {
            TextRenderer.DrawText(e.Graphics, "Chưa có logo", Theme.Small, ClientRectangle, Theme.Muted,
                Painting.OneLine | TextFormatFlags.HorizontalCenter);
            return;
        }
        var scale = System.Math.Min((Width - 12f) / picture.Width, (Height - 12f) / picture.Height);
        var (width, height) = (picture.Width * scale, picture.Height * scale);
        e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        e.Graphics.DrawImage(picture, (Width - width) / 2, (Height - height) / 2, width, height);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            picture?.Dispose();
        base.Dispose(disposing);
    }

    /// <summary>Copied into memory, so the file can be replaced while it is shown.</summary>
    private static Bitmap? Read(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return null;
        try
        {
            using var file = Image.FromStream(new MemoryStream(File.ReadAllBytes(path)));
            return new Bitmap(file);
        }
        catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
