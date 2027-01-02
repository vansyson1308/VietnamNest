#nullable enable
using System.Windows.Forms;
using OpenNest.Product.Controls;
using VietnamNest.Shop.Orders;

namespace OpenNest.Product.Pages.Signs.Dialogs;

/// <summary>Everything about the customer that goes on the quote.</summary>
internal sealed class CustomerDialog : ShopDialog
{
    private readonly TextField name = new("Tên người hoặc tên cửa hàng");
    private readonly TextField phone = new("Số điện thoại, Zalo");
    private readonly TextField address = new("Nơi giao hoặc lắp", 2);
    private readonly TextField taxCode = new("Khi khách cần hoá đơn");
    private readonly Customer before;

    public CustomerDialog(Customer customer) : base("Khách hàng")
    {
        before = customer;
        name.Fill(customer.Name);
        phone.Fill(customer.Phone);
        address.Fill(customer.Address);
        taxCode.Fill(customer.TaxCode);
        address.Input.ScrollBars = ScrollBars.None;
        SetContent(Ui.Stack(Theme.Space, Ui.Field("Tên khách", name), Ui.Field("Điện thoại", phone),
            Ui.Field("Địa chỉ", address), Ui.Field("Mã số thuế", taxCode)));
        AddConfirm("Xong");
        AddCancel();
    }

    public Customer Customer => before with
    {
        Name = name.Value,
        Phone = phone.Value,
        Address = address.Value,
        TaxCode = taxCode.Value,
    };
}
