Tên: Xếp tấm nâng cao
Ngắn: Xếp tấm nâng cao
Tóm: Cửa sổ xếp hình riêng cho việc cần tự tay sắp chi tiết, cắt chung cạnh, đặt thứ tự cắt.

Hầu hết đơn không cần cửa sổ này. Nút [[Xếp tấm]] ở trang Làm biển và Báo giá laser đã xếp sẵn. Mở [[Xếp tấm nâng cao]] ở góc dưới bên trái khi muốn tự kéo từng chi tiết.

>! Cửa sổ này làm việc với file `.nest` riêng. Nó không nối với đơn hàng, báo giá và kho tấm thừa. Xếp ở đây thì giá trong đơn không đổi theo.

!! nang-cao.png | Cửa sổ xếp tấm nâng cao
1 24 148
2 95 100
3 310 66
4 440 200
5 72 605

1. Nhập bản vẽ vào danh sách.
2. Danh sách bản vẽ và danh sách tấm.
3. [[Cách xếp]] và [[Xếp tự động]].
4. Tấm đang xem. Lăn chuột để phóng, giữ nút giữa để kéo.
5. Tiến độ: xếp đủ chi tiết chưa, đã lập đường cắt chưa.

## Làm thử một bản xếp {#lam-thu}

1. [[Tệp]] > [[Mới]].
2. [[Bản xếp]] > [[Nhập bản vẽ]], chọn file DXF.
3. Xem lại lớp và số lượng, bấm [[Nhận]].
4. [[Bản xếp]] > [[Xếp tự động]] > [[Bắt đầu xếp]].
5. [[Tệp]] > [[Xuất tấm...]], chọn DXF.

## Nhập bản vẽ {#nhap}

Hộp [[Chuyển đổi CAD]] hiện từng file. Bỏ dấu lớp không cắt. Gõ số lượng ở ô [[SL]]. Cỡ hiện theo mm, thấy số quá nhỏ là file vẽ inch.

## Xếp tự động và xếp tay {#xep}

- [[Xếp tự động]]: chọn số lượng, khổ tấm, góc xoay cho từng bản vẽ.
- Kéo bản vẽ từ danh sách vào tấm để đặt tay.
- [[Xem]] > [[Kiểm tra chồng nhau]] tô đỏ chỗ hai chi tiết đè lên nhau.
- [[Bản xếp]] > [[Kiểm tra bản xếp...]] trước khi xuất.

| Phím | Việc |
|---|---|
| ((X)), ((Shift+X)) | Đẩy chi tiết sang trái, sang phải tới khi chạm |
| ((Y)), ((Shift+Y)) | Đẩy xuống, đẩy lên tới khi chạm |
| Bấm nút giữa | Xoay 90° |
| ((Shift)) và lăn chuột | Xoay từng nấc |
| ((F)) | Vừa khung nhìn |
| ((Delete)) | Xoá chi tiết đang chọn |
| ((Ctrl+Z)), ((Ctrl+Y)) | Hoàn tác, làm lại |

## Đường xả tấm {#duong-xa}

[[Tấm]] > [[Đường xả tấm]] kẻ đường cắt rời phần tấm còn lại. Bấm phím cách để đổi dọc, ngang. Bấm chuột để đặt, ((Esc)) để dừng. [[Cắt ngắn/nối dài đường xả]] chỉnh chỗ hai đường gặp nhau.

## Giàn đỡ {#gian-do}

[[Bản xếp]] > [[Giàn đỡ...]] khai khoảng cách nan của bàn máy. App dùng để biết chi tiết nào dễ lật và cần cầu nối.

## Dự toán và thời gian cắt {#du-toan}

[[Bản xếp]] > [[Dự toán...]] tính theo [[Công cụ]] > [[Đơn giá xưởng...]]. Đơn giá này khai riêng, không lấy từ trang Bảng giá. Báo giá cho khách thì dùng trang Làm biển hoặc Báo giá laser.

## Tem chi tiết {#tem}

[[Tệp]] > [[Tem chi tiết...]] in tem tên, cỡ, số lượng cho từng loại chi tiết.

## Xuất file {#xuat}

[[Tệp]] > [[Xuất tấm...]] hoặc [[Xuất mọi tấm...]] ra DXF, SVG. Bản này không kèm bộ xuất G-code cho cửa sổ nâng cao. Cần G-code thì xuất từ trang Làm biển hoặc Báo giá laser, hoặc mở DXF trong Aspire, ArtCAM.

Kiểm file như ở [Mở file trên máy](may-cat.html#cat-thu).
