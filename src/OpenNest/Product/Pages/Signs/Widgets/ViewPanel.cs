#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Model;
using OpenNest.Product.Pages.Signs.Pictures;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Signs;
using VietnamNest.Shop.Workflows;

namespace OpenNest.Product.Pages.Signs.Widgets;

internal enum SignView
{
    Front,
    Faces,
    Backs,
    Sides,
    Sheets,
}

/// <summary>The middle: the sign, its layers and its sheets, with what is worth knowing under them.</summary>
internal sealed class ViewPanel : Panel
{
    private const int NoticeHeight = 148;

    private readonly SignDesk desk;
    private readonly ShopSession session;
    private readonly SegmentBar views = new("Mặt trước", "Mặt chữ", "Đáy, LED", "Thành", "Tấm")
    {
        Dock = DockStyle.Top,
    };
    private readonly CheckBox night = new() { Text = "Xem ban đêm", AutoSize = true, Font = Theme.Small };
    private readonly QuietButton tryOnPhoto = new("Ướm lên ảnh", IconKind.Photo);
    private readonly SheetBar sheets = new();
    private readonly LinkButton layOutAgain = new("Xếp lại");
    private readonly ShapeView canvas = new() { Dock = DockStyle.Fill };
    private readonly StripList strips = new() { Dock = DockStyle.Fill, Visible = false };
    private readonly Label caption = Ui.Muted("");
    private readonly Panel tools = new() { Dock = DockStyle.Top, Height = Theme.FieldHeight + 4 };
    private readonly Panel below = new() { Dock = DockStyle.Bottom, AutoScroll = true, Height = NoticeHeight };
    private readonly NoticeList notices = new() { Dock = DockStyle.Top };
    private Scene? scene;
    private object? picked;
    private (SignView View, int Sheet, Guid Item) shown;

    public ViewPanel(SignDesk desk, ShopSession session)
    {
        (this.desk, this.session) = (desk, session);
        BackColor = Theme.Page;
        caption.Dock = DockStyle.Bottom;
        caption.AutoSize = false;
        caption.AutoEllipsis = true;
        caption.Height = Theme.Small.Height + 10;
        caption.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        below.Controls.Add(notices);
        below.Padding = new Padding(0, 4, 0, 0);
        sheets.Dock = DockStyle.Fill;
        layOutAgain.Dock = DockStyle.Right;
        tryOnPhoto.Dock = DockStyle.Right;
        Ui.Tip(tryOnPhoto, "Xem biển trên ảnh mặt tiền của khách, đúng cỡ thật");
        night.Location = new System.Drawing.Point(2, 9);
        tools.Controls.Add(sheets);
        tools.Controls.Add(layOutAgain);
        tools.Controls.Add(tryOnPhoto);
        tools.Controls.Add(night);
        Controls.Add(canvas);
        Controls.Add(strips);
        Controls.Add(caption);
        Controls.Add(Busy);
        Controls.Add(below);
        Controls.Add(tools);
        Controls.Add(views);
        Busy.Dock = DockStyle.Bottom;
        Control[] order = [views, tools, canvas, strips, caption, Busy, below];
        for (var i = 0; i < order.Length; i++)
            order[i].TabIndex = i;
        Listen();
    }

    /// <summary>The person asks for the sheets to be laid out once more.</summary>
    public event EventHandler? LayOutClicked;

    /// <summary>The person wants to see the sign on a photo of the customer's house.</summary>
    public event EventHandler? PhotoClicked;

    public BusyBar Busy { get; } = new();

    public bool IsNight
    {
        get => night.Checked;
        set => night.Checked = value;
    }

    /// <summary>The caption gets its height first, so the picture is given what is left.</summary>
    protected override void OnLayout(LayoutEventArgs e)
    {
        FitCaption();
        base.OnLayout(e);
    }

    private SignView View => (SignView)views.SelectedIndex;
    private int? PickedGlyph => picked as int?;

    public void Show(SignView view)
    {
        views.SelectedIndex = (int)view;
        picked = null;
        ShowItem();
    }

    public void Pick(object? tag)
    {
        picked = tag;
        ShowItem();
    }

    public void ShowItem()
    {
        var item = desk.Input.Item.Key;
        if (shown.Item != item)
            picked = null;
        sheets.Show(AllSheets(), session.Prices);
        sheets.Visible = View == SignView.Sheets;
        layOutAgain.Visible = View == SignView.Sheets && desk.Layout is not null && !desk.IsLayingOut;
        night.Visible = tryOnPhoto.Visible = View == SignView.Front;
        tryOnPhoto.Enabled = desk.Draft is { Build.Artwork.Glyphs.Count: > 0 } && !desk.IsWorking;
        tools.Visible = View is SignView.Front or SignView.Sheets;
        strips.Visible = View == SignView.Sides;
        canvas.Visible = View != SignView.Sides;
        if (View == SignView.Sides)
            strips.Show(desk.Draft?.Build.Returns ?? [], PickedGlyph);
        ShowScene(keepView: shown == (View, sheets.SelectedIndex, item));
        shown = (View, sheets.SelectedIndex, item);
        ShowNotices();
    }

    private void Listen()
    {
        views.Picked += (_, _) => Show(View);
        night.CheckedChanged += (_, _) => ShowItem();
        sheets.Picked += (_, _) => ShowItem();
        layOutAgain.Click += (_, _) => LayOutClicked?.Invoke(this, EventArgs.Empty);
        tryOnPhoto.Click += (_, _) => PhotoClicked?.Invoke(this, EventArgs.Empty);
        canvas.ShapeClicked += Pick;
        canvas.SizeChanged += (_, _) => FitScene(keepView: true);
        canvas.PaintOver += (graphics, map) =>
        {
            scene?.Paint(graphics, map, picked);
            if (!desk.IsWorking || scene is null || View == SignView.Sheets)
                return;
            // Old results stay in place but step back until the new ones are in.
            using var veil = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(120, canvas.BackColor));
            graphics.FillRectangle(veil, canvas.ClientRectangle);
        };
        notices.NoticeClicked += notice =>
        {
            if (View == SignView.Sheets)
                views.SelectedIndex = (int)SignView.Front;
            Pick(notice.Glyphs[0]);
        };
    }

    private List<CutSheet> AllSheets() =>
        desk.Layout?.Plans.SelectMany(plan => plan.Sheets).Where(sheet => sheet.Parts.Count > 0).ToList() ?? [];

    private void ShowScene(bool keepView)
    {
        scene = MakeScene();
        canvas.EmptyText = View != SignView.Sheets ? "Gõ chữ bên trái, biển hiện ra ở đây."
            : desk.IsLayingOut ? "Đang xếp các chi tiết lên tấm..."
            : "Bấm Xếp tấm để xem từng tấm.";
        canvas.BackColor = scene?.Background ?? Theme.Surface;
        FitScene(keepView);
        ShowCaption();
    }

    /// <summary>Dimensions need a fixed room in pixels, so how many millimeters that is depends on the size.</summary>
    private void FitScene(bool keepView)
    {
        if (scene is null)
        {
            canvas.Show([], keepView: false);
            return;
        }
        var bounds = scene.Bounds;
        var room = 2.0 * (ShapeViewMargin + scene.MarginPixels);
        var scale = System.Math.Min((canvas.Width - room) / System.Math.Max(1, bounds.Width),
            (canvas.Height - room) / System.Math.Max(1, bounds.Height));
        canvas.Show(scene.Shapes, keepView, scale > 0 ? scene.MarginPixels / scale : 0);
    }

    private const int ShapeViewMargin = 24;

    private Scene? MakeScene()
    {
        if (View == SignView.Sheets)
        {
            return sheets.Selected is { } sheet
                ? new SheetScene(sheet, desk.Layout?.Offcuts ?? [], session.Prices,
                    desk.ColorsOn(sheet.Stock.MaterialId).FirstOrDefault() ?? "")
                : null;
        }
        if (desk.Draft is not { Build: { Artwork.Glyphs.Count: > 0 } build })
            return null;
        return View switch
        {
            SignView.Faces => LayerScene.Front(build, session.Prices),
            SignView.Backs => LayerScene.Back(build, session.Prices),
            SignView.Front => new FrontScene(build, session.Prices, IsNight, !Privacy.HidesCosts),
            _ => null,
        };
    }

    private void ShowCaption()
    {
        var build = desk.Draft?.Build;
        caption.Text = picked switch
        {
            int glyph when build is not null && !Privacy.HidesCosts => LetterText.Of(build, glyph),
            PlacedPart part => $"{part.Part.Name}, mã {part.Part.Id}",
            _ => scene?.Caption is { Length: > 0 } text ? text
                : View == SignView.Front && build is { Artwork.Glyphs.Count: > 0 } && !Privacy.HidesCosts
                    ? "Bấm vào một chữ để xem chữ đó làm được không." : "",
        };
        Ui.Tip(caption, caption.Text);
        FitCaption();
    }

    /// <summary>A long line about a letter goes on below, in place of part of the picture.</summary>
    private void FitCaption()
    {
        var lines = Painting.Measure(caption.Text, Theme.Small).Width > Width ? 2 : 1;
        caption.Height = Theme.Small.Height * lines + 10;
    }

    private void ShowNotices()
    {
        IReadOnlyList<Notice> texts = Privacy.HidesCosts ? []
            : PickedGlyph is { } glyph && desk.Draft is { } draft ? LetterText.NoticesOf(draft.Build, glyph)
            : desk.Notices;
        notices.Show(texts);
        below.Visible = texts.Count > 0;
        below.Height = System.Math.Min(NoticeHeight, notices.Height + 6);
    }
}
