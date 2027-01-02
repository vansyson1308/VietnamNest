# VietnamNest

Phần mềm Windows cho xưởng làm biển quảng cáo và xưởng cắt laser: gõ tên biển hoặc đưa file khách gửi, ra báo giá, lãi,
tấm vật tư đã xếp, file cắt và dưỡng lắp. Giao diện và bản in tiếng Việt, chạy không cần mạng, không cần CorelDRAW.

*A Vietnamese edition of [OpenNest](https://github.com/ajisaacs/OpenNest) for sign makers and laser shops. The original
English README is in [docs/upstream-README.md](docs/upstream-README.md).*

![Trang Làm biển: chữ nổi có dấu, LED, giá và lãi của một biển](help/vi/anh/bien.png)

> **Đang thử.** Chưa xưởng nào dùng thật, và **chưa dạng file nào được cắt trên máy thật**. Mọi file cắt phải chạy không
> tải rồi cắt thử một chi tiết trước. Giá có sẵn là giá mẫu, xưởng phải nhập giá của mình.
> Việc còn phải thử: [docs/thu-o-xuong.md](docs/thu-o-xuong.md).

## Làm được gì

**Làm biển chữ nổi**
- Gõ tên biển có dấu tiếng Việt, chọn kiểu chữ: mica sáng mặt chân formex hoặc hông nhôm, inox mặt mica, inox hắt chân, tôn
  hoặc inox không đèn, mica dán formex, alu khoét độn mica, chữ cắt phẳng. Logo thì nhập từ DXF, DWG, SVG, PDF, AI.
- Chỉ ra dấu quá nhỏ và nét quá hẹp không đặt được LED, và chữ phải cao bao nhiêu thì làm được.
- Rải LED, chia nhánh dây, chọn nguồn, tính mét thành.
- Giá bán đặt cạnh giá vốn bóc từ hình thật, thấy lãi trước khi báo khách.

**Báo giá cắt laser**
- Thả nhiều file DXF, DWG, SVG, PDF, AI một lúc. App đo mét cắt, số lỗ, khối lượng, xếp tấm rồi ra giá.
- Soi file: nét hở, nét trùng, sai đơn vị, chi tiết quá nhỏ. Nét hở nhỏ và nét trùng sửa được ngay, có ghi đã sửa gì.

![Trang Cắt laser: chi tiết đã xếp lên tấm và giá](help/vi/anh/laser-tam.png)

**Dùng chung**
- Đơn hàng, báo giá, phiếu sản xuất, phiếu cắt, phiếu giao hàng, tem tấm thừa, dưỡng lắp tỉ lệ 1:1 có mã từng mảnh dấu.
- Kho tấm thừa: cắt xong thì phần còn lại vào kho, đơn sau dùng trước.
- Xuất DXF cho RDWorks, LightBurn, CypCut; DXF R12 cho phần mềm cũ; SVG cho LightBurn; G-code cho NcStudio, Mach3,
  RichAuto.
- Dữ liệu nằm trong một thư mục trên máy xưởng, không gửi đi đâu, sao lưu ra một file bằng một nút.

Chưa làm: đọc file `.cdr`, ghi file `.rd`, quản lý công nợ, chạy trên Windows 7.

## Hướng dẫn

Trong app bấm **F1** hoặc nút **Hướng dẫn** để mở đúng phần nói về trang đang xem. Xem ngoài app: mở
[help/vi/index.html](help/vi/index.html) sau khi tải repo về. Sửa hướng dẫn: [docs/desktop-help.md](docs/desktop-help.md).

## Cài đặt

Cần Windows 10 hoặc 11, 64 bit. Bộ cài đã kèm .NET.

Chưa có bản phát hành công khai. Bộ cài lấy ở tab **Actions**, lần chạy **Installer** mới nhất, mục `VietnamNest-bo-cai`
(phải đăng nhập GitHub). Bộ cài chưa ký số nên Windows sẽ hỏi: bấm **More info**, rồi **Run anyway**. Chỉ làm vậy với file
lấy đúng chỗ này và đúng mã trong `SHA256.txt`.

## Dựng từ mã nguồn

Cần Windows và [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet build OpenNest.sln
dotnet run --project src/OpenNest/OpenNest.csproj
dotnet test tests/VietnamNest.Shop.Tests
dotnet test tests/VietnamNest.Shop.UiTests      # chỉ chạy trên Windows
./scripts/Publish-Windows.ps1                   # bộ cài
```

| Chỗ | Có gì |
|---|---|
| `src/VietnamNest.Shop` | Chữ, LED, giá, soi file, file cắt, bản in, dữ liệu xưởng |
| `src/OpenNest/Product` | Giao diện xưởng |
| `src/OpenNest*` còn lại | OpenNest: bộ máy xếp hình và cửa sổ **Xếp tấm nâng cao** |
| `help/vi` | Hướng dẫn tiếng Việt |
| `docs/` | [Dựng bộ cài](docs/releasing.md), [cấp khoá để bán](docs/ban-hang.md), [từ dùng trong app](docs/vietnamese-terms.md), tài liệu kỹ thuật của OpenNest |

## Giấy phép và ghi công

Giấy phép MIT, xem [LICENSE](LICENSE).

VietnamNest dựa trên [OpenNest](https://github.com/ajisaacs/OpenNest), Copyright (c) 2026 AJ Isaacs, giấy phép MIT. Bộ máy
xếp hình, đọc ghi bản vẽ và cửa sổ xếp tấm nâng cao là của OpenNest. Tác giả OpenNest không tham gia và không chịu trách
nhiệm về bản này: lỗi của VietnamNest thì báo ở repo này, đừng báo cho OpenNest.

Thư viện đi kèm và giấy phép của từng thư viện nằm trong app, mục **Giới thiệu**.
