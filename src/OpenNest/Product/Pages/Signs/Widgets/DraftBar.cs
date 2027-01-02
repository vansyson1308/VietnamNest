#nullable enable
using System;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Model;

namespace OpenNest.Product.Pages.Signs.Widgets;

/// <summary>Offers work that was on screen when the app last closed.</summary>
internal sealed class DraftBar : Panel
{
    private readonly Label text = Ui.Text("");

    public DraftBar()
    {
        Dock = DockStyle.Top;
        Height = Theme.FieldHeight + Theme.Gap * 2;
        Padding = new Padding(0, 0, 0, Theme.Gap);
        Visible = false;
        var resume = new QuietButton("Làm tiếp", IconKind.Check) { Margin = new Padding(0) };
        var drop = new LinkButton("Bỏ đi") { Margin = new Padding(0) };
        var row = Ui.Columns(Theme.Gap, [1, 0, 0], text, resume, drop);
        row.Dock = DockStyle.Fill;
        row.BackColor = Theme.AccentSoft;
        row.Padding = new Padding(Theme.Gap, 4, 4, 4);
        Controls.Add(row);
        resume.Click += (_, _) =>
        {
            var left = Offered!;
            Close();
            Resumed?.Invoke(left);
        };
        drop.Click += (_, _) =>
        {
            Close();
            Dropped?.Invoke();
        };
    }

    /// <summary>The work nobody has answered for yet, or null.</summary>
    public UnsavedSigns? Offered { get; private set; }

    public event Action<UnsavedSigns>? Resumed;
    public event Action? Dropped;

    public void Offer(UnsavedSigns left)
    {
        Offered = left;
        var at = left.SavedAt.ToString("HH:mm 'ngày' dd/MM", CultureInfo.InvariantCulture);
        text.Text = $"Còn biển “{left.Input.Items.First().Title}” làm dở lúc {at}, chưa lưu.";
        Visible = true;
    }

    private void Close()
    {
        Offered = null;
        Visible = false;
    }
}
