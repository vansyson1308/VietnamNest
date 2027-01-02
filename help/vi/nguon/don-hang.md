Tên: Đơn hàng và bản in
Ngắn: Đơn hàng và bản in
Tóm: Tìm đơn cũ, đổi trạng thái, in lại phiếu, nhân bản đơn.

!! don-hang.png | Trang Đơn hàng
1 241 102
2 598 102
3 230 200
4 1262 311
5 973 440
6 987 570
7 1218 570
8 987 614
9 1202 34

1. Tìm theo số đơn, tên khách, số điện thoại hoặc tên biển. Không cần gõ dấu.
2. Lọc theo trạng thái.
3. Bấm một lần để xem bên phải. Bấm đúp để mở đơn.
4. Đổi trạng thái đơn.
5. Tổng tiền, giá vốn và lãi. Bấm ((F8)) để giấu giá vốn.
6. [[Mở đơn]]: sửa tiếp trên trang đã làm ra đơn.
7. [[In]]: in lại bất kỳ phiếu nào.
8. [[Nhân bản]]: đơn mới giống đơn này, dùng khi khách đặt lại.
9. [[Đơn mới]].

## Trạng thái đơn {#trang-thai}

| Trạng thái | Nghĩa | App làm thêm gì |
|---|---|---|
| [[Đã báo giá]] | Mới gửi giá, khách chưa trả lời | |
| [[Khách chốt]] | Khách đồng ý, đã cọc | |
| [[Đang làm]] | Đã giao việc cho thợ | |
| [[Đã cắt]] | Cắt xong mọi tấm | Nhập tấm thừa vào kho, trừ tấm thừa đã dùng |
| [[Đã giao]] | Khách nhận hàng | |
| [[Đã huỷ]] | Khách bỏ | Nhả tấm thừa đang giữ cho đơn. Đơn vẫn còn trong danh sách |

Đưa đơn từ [[Đã cắt]] về trước thì tấm thừa của đơn ra khỏi kho. App hỏi trước khi làm.

## Các bản in {#ban-in}

| Bản in | Đưa cho | Có gì |
|---|---|---|
| [[Báo giá]] | Khách | Hình biển có kích thước, hạng mục, thuế, tổng tiền, điều kiện. Không in giá vốn và lãi |
| [[Phiếu sản xuất]] | Thợ | Chỗ cần nhớ, vật tư, tên từng mảnh, sơ đồ LED, số đo thành. Không có tiền |
| [[Phiếu cắt từng tấm]] | Thợ đứng máy | Hình mỗi tấm, số thứ tự từng chi tiết, ô đánh dấu |
| [[Phiếu giao hàng]] | Khách ký nhận | Tên hàng, số lượng, chỗ ghi thiếu hỏng |
| [[Dưỡng lắp tỉ lệ 1:1]] | Thợ lắp | Nét chữ cỡ thật, tâm lỗ khoan. Xem [Dưỡng lắp](duong-lap.html) |

!! in-bao-gia.png | Báo giá gửi khách, dữ liệu ví dụ
!! in-phieu-cat.png | Phiếu cắt: số trên hình khớp số trong danh sách
!! in-phieu-san-xuat.png | Phiếu sản xuất: chỗ cần nhớ nằm trên cùng

>i Còn dòng "Theo bảng giá mẫu, xưởng chưa xác nhận giá" trên báo giá thì vào [Bảng giá](bang-gia.html#xac-nhan) xác nhận giá xưởng.

Báo giá và phiếu giao hàng không thay hoá đơn GTGT.

Bản in là file PDF, nằm trong thư mục dữ liệu xưởng, mỗi đơn một thư mục. Đang mở bản cũ mà in lại thì app ghi thêm file mới có số (2).

## Xoá và lấy lại {#xoa}

[[Xoá]] đưa đơn vào [[Đơn đã xoá]], chưa mất hẳn. Muốn lấy lại: bấm [[Đơn đã xoá]], chọn đơn, bấm [[Khôi phục đơn]].

## Giá của đơn cũ có đổi theo bảng giá mới không {#gia-cu}

Không. Mở đơn cũ vẫn thấy giá đã báo khách. Chỉ khi sửa biển trong đơn, app mới tính lại theo bảng giá hôm nay. Trang Báo giá laser có nút [[Tính lại theo giá hôm nay]].
