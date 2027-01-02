#nullable enable
using System;
using System.Linq;
using System.Windows.Forms;
using Clipper2Lib;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Signs.Widgets;

/// <summary>Draws a file's shapes at another height.</summary>
internal static class ArtworkScale
{
    public static ArtworkFile To(ArtworkFile file, double heightMm)
    {
        if (file.HeightMm <= 0 || heightMm <= 0)
            return file;
        var factor = heightMm / file.HeightMm;
        return file with
        {
            HeightMm = heightMm,
            Shapes = file.Shapes.Select(shape => new PathsD(shape.Select(path =>
                new PathD(path.Select(point => new PointD(point.x * factor, point.y * factor)))))).ToList(),
        };
    }
}

/// <summary>For a sign from a drawing file: which file, and how high it really is.</summary>
internal sealed class ArtworkEditor : StackGrid
{
    private readonly Label name = Ui.Text("", Theme.BodyBold);
    private readonly NumberBox height = new("mm", 10, 10_000, 1)
    {
        Width = 130,
        Step = 10,
        ReturnsToLastGood = true,
        AccessibleName = "Cao thật cả hình",
    };

    public ArtworkEditor()
    {
        var replace = new LinkButton("Chọn file khác", IconKind.Folder);
        Fill(Theme.Gap, name, Ui.Columns(Theme.Gap, [1, 0], Ui.Text("Cao thật cả hình"), height), replace);
        replace.Click += (_, _) => ReplaceClicked?.Invoke(this, EventArgs.Empty);
        height.ValueChanged += (_, _) =>
        {
            if (height.Value is { } mm)
                HeightPicked?.Invoke(mm);
        };
    }

    public event Action<double>? HeightPicked;
    public event EventHandler? ReplaceClicked;

    public void Show(ArtworkFile? file)
    {
        if (file is null)
            return;
        name.Text = file.FileName;
        if (height.Value is not { } shown || System.Math.Abs(shown - file.HeightMm) > 0.05)
            height.Value = file.HeightMm;
    }
}
