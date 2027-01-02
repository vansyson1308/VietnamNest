#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenNest.Product.Controls;
using OpenNest.Product.Pages.Signs.Dialogs;
using OpenNest.Product.Pages.Signs.Model;
using VietnamNest.Shop.Orders;
using VietnamNest.Shop.Pricing;

namespace OpenNest.Product.Pages.Signs.Widgets;

/// <summary>Who the order is for. Typing a name offers customers of earlier orders.</summary>
internal sealed class CustomerBar : TableLayoutPanel
{
    private readonly SignDesk desk;
    private readonly CustomerBook book;
    private readonly TextField name = new("Tên khách (để trống cũng được)") { Width = 230 };
    private readonly TextField phone = new("Điện thoại") { Width = 130 };
    private readonly SegmentBar kind = new("Khách lẻ", "Giá thợ");
    private readonly LinkButton more = new("Địa chỉ...", IconKind.Edit);
    private readonly SuggestionList suggestions = new();

    public CustomerBar(SignDesk desk, CustomerBook book)
    {
        (this.desk, this.book) = (desk, book);
        Margin = new Padding(0);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        ColumnCount = 4;
        RowCount = 1;
        RowStyles.Add(new RowStyle(SizeType.AutoSize));
        name.Input.AccessibleName = "Tên khách";
        phone.Input.AccessibleName = "Điện thoại khách";
        Control[] controls = [name, phone, kind, more];
        for (var i = 0; i < controls.Length; i++)
        {
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            controls[i].Margin = new Padding(0, 0, Theme.Gap, 0);
            controls[i].Anchor = AnchorStyles.Left;
            Controls.Add(controls[i], i, 0);
        }
        Listen();
    }

    public TextField NameField => name;

    /// <summary>Shorter fields, for a narrow screen.</summary>
    public bool IsNarrow
    {
        set => (name.Width, phone.Width) = value ? (164, 112) : (230, 130);
    }

    public void ShowItem()
    {
        var customer = desk.Input.Customer;
        if (name.Value != customer.Name)
            name.Fill(customer.Name);
        if (phone.Value != customer.Phone)
            phone.Fill(customer.Phone);
        kind.SelectedIndex = customer.Kind == CustomerKind.Trade ? 1 : 0;
    }

    /// <summary>Reads the customers of saved orders again, in the background.</summary>
    public async Task RefreshAsync()
    {
        try
        {
            await Task.Run(book.Refresh);
        }
        catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException)
        {
            // Without the list nothing is suggested; typing still works.
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            suggestions.Dispose();
        base.Dispose(disposing);
    }

    private void Listen()
    {
        name.ValueChanged += (_, _) =>
        {
            Edit(customer => customer with { Name = name.Value }, "customer");
            suggestions.Show(name, name.Value.Length < 2 ? [] : book.Find(name.Value));
        };
        name.Input.KeyDown += suggestions.HandleKey;
        name.Input.LostFocus += (_, _) => suggestions.CloseUnlessUsed();
        suggestions.Chosen += Recall;
        phone.ValueChanged += (_, _) => Edit(customer => customer with { Phone = phone.Value }, "phone");
        kind.Picked += (_, _) => Edit(customer => customer with
        {
            Kind = kind.SelectedIndex == 1 ? CustomerKind.Trade : CustomerKind.Retail,
        }, null);
        more.Click += (_, _) =>
        {
            using var dialog = new CustomerDialog(desk.Input.Customer);
            if (dialog.ShowDialog(FindForm()) == DialogResult.OK)
                Edit(_ => dialog.Customer, null);
        };
    }

    private void Recall(KnownCustomer known)
    {
        var customer = book.Recall(known) ?? new Customer { Name = known.Name, Phone = known.Phone };
        Edit(_ => customer, null);
    }

    private void Edit(Func<Customer, Customer> change, string? field) =>
        desk.Edit(input => input with { Customer = change(input.Customer) }, field);

    /// <summary>A short list under the name that never takes the keyboard away from it.</summary>
    private sealed class SuggestionList : IDisposable
    {
        private const int RowHeight = 32;

        private readonly ListBox list = new()
        {
            BorderStyle = BorderStyle.None,
            Font = Theme.Body,
            ItemHeight = RowHeight,
            DrawMode = DrawMode.OwnerDrawFixed,
            IntegralHeight = false,
        };
        private readonly ToolStripDropDown popup;
        private readonly ToolStripControlHost host;

        public SuggestionList()
        {
            host = new ToolStripControlHost(list) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false };
            popup = new ToolStripDropDown
            {
                AutoClose = false,
                Padding = new Padding(1),
                BackColor = Theme.FieldBorder,
            };
            popup.Items.Add(host);
            list.MouseClick += (_, e) => Choose(list.IndexFromPoint(e.Location));
            list.DrawItem += DrawRow;
        }

        public event Action<KnownCustomer>? Chosen;

        public void Show(Control under, IReadOnlyList<KnownCustomer> customers)
        {
            list.Items.Clear();
            if (customers.Count == 0 || !under.ContainsFocus)
            {
                popup.Close();
                return;
            }
            list.Items.AddRange([.. customers]);
            host.Size = list.Size = new Size(System.Math.Max(320, under.Width), customers.Count * RowHeight + 2);
            if (!popup.Visible)
                popup.Show(under, new Point(0, under.Height + 2));
        }

        public void HandleKey(object? sender, KeyEventArgs e)
        {
            if (!popup.Visible)
                return;
            var step = e.KeyCode switch { Keys.Down => 1, Keys.Up => -1, _ => 0 };
            if (step != 0)
                list.SelectedIndex = System.Math.Clamp(list.SelectedIndex + step, 0, list.Items.Count - 1);
            else if (e.KeyCode == Keys.Enter && list.SelectedIndex >= 0)
                Choose(list.SelectedIndex);
            else if (e.KeyCode == Keys.Escape)
                popup.Close();
            else
                return;
            e.Handled = e.SuppressKeyPress = true;
        }

        public void CloseUnlessUsed()
        {
            if (!list.Focused && !list.ClientRectangle.Contains(list.PointToClient(Cursor.Position)))
                popup.Close();
        }

        public void Dispose() => popup.Dispose();

        private void Choose(int row)
        {
            if (row < 0 || row >= list.Items.Count)
                return;
            var customer = (KnownCustomer)list.Items[row];
            popup.Close();
            Chosen?.Invoke(customer);
        }

        private void DrawRow(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0)
                return;
            using var back = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? Theme.AccentSoft : Theme.Surface);
            e.Graphics.FillRectangle(back, e.Bounds);
            TextRenderer.DrawText(e.Graphics, list.Items[e.Index].ToString(), Theme.Body,
                Rectangle.Inflate(e.Bounds, -6, 0), Theme.Text, Painting.OneLine);
        }
    }
}
