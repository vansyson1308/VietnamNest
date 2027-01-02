#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Clipper2Lib;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Importing;
using VietnamNest.Shop.Signs;
using ShopRegion = VietnamNest.Shop.Shapes.Region;

namespace OpenNest.Product.Pages.Signs.Dialogs;

/// <summary>Shows what was read from a drawing file and asks how high it really is.</summary>
internal sealed class ArtworkDialog : ShopDialog
{
    private const int PictureHeight = 260;
    private const int MostNotices = 4;

    private readonly ImportedDrawing drawing;
    private readonly ShapeView picture = new() { Height = PictureHeight };
    private readonly NumberBox height = new("mm", 10, 10_000, 1) { Width = 140, Step = 10 };
    private readonly Label width = Ui.Muted("");
    private readonly CheckBox byColor = new()
    {
        Text = "Mỗi màu là một mảnh riêng, màu này dán lên màu kia",
        AutoSize = true,
        Margin = new Padding(0),
    };

    public ArtworkDialog(ImportedDrawing drawing) : base($"Hình từ {drawing.FileName}", 620)
    {
        this.drawing = drawing;
        height.Value = System.Math.Round(Artwork(null).HeightMm, 1);
        var notices = new NoticeList();
        notices.Show(Notices());
        byColor.Visible = drawing.Shapes.Count(group => group.Shapes.Count > 0) > 1;
        var size = Ui.Columns(Theme.Space, [0, 1], Ui.Field("Cao thật cả hình", height), Ui.Field("Ngang", width));
        SetContent(Ui.Stack(Theme.Space, picture, size, byColor, notices));
        AddConfirm("Dùng hình này");
        AddCancel();
        height.ValueChanged += (_, _) => ShowWidth();
        byColor.CheckedChanged += (_, _) => ShowPicture();
        ShowPicture();
        ShowWidth();
    }

    /// <summary>The shapes at the height typed.</summary>
    public ArtworkFile Chosen => Artwork(height.Value);

    protected override bool Confirm() => height.IsValid;

    private ArtworkFile Artwork(double? heightMm) => drawing.ToArtwork(heightMm, byColor.Checked);

    private IReadOnlyList<Notice> Notices()
    {
        var unit = drawing.Units.SuggestedFactor is { } factor
            ? new[] { new Notice(NoticeLevel.Warning, $"{drawing.Units.Reason} Cỡ có lẽ đúng: cao "
                + $"{NumberText.Format(drawing.HeightMm * factor, 0)} mm. Gõ lại chiều cao thật vào ô trên.") }
            : [];
        var all = drawing.Notices.OrderByDescending(notice => notice.Level).ToList();
        var left = all.Count - MostNotices;
        return [.. unit, .. all.Take(MostNotices), .. left > 0
            ? new[] { new Notice(all[MostNotices].Level, $"Còn {left} điều nữa. Mở file ở Báo giá laser để xem hết.") }
            : []];
    }

    private void ShowPicture() => picture.Show(Artwork(null).Shapes.Select(shape => new ViewShape
    {
        Area = ShopRegion.From(shape),
        Fill = Theme.AccentSoft,
        Line = Theme.Accent,
    }).ToList(), keepView: false);

    private void ShowWidth()
    {
        var file = Artwork(null);
        if (height.Value is not { } mm || file.HeightMm <= 0)
            return;
        var bounds = Clipper.GetBounds(new PathsD(file.Shapes.SelectMany(shape => shape)));
        width.Text = $"{NumberText.Format(bounds.Width * mm / file.HeightMm, 0)} mm";
    }
}
