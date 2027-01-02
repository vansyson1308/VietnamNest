Tên: Báo giá cắt laser từ file khách
Ngắn: Báo giá cắt laser
Tóm: Thả file khách gửi vào, xem lại vật liệu và số lượng, xếp tấm, ra báo giá theo mét cắt và số lỗ.

## 1. Thả file vào {#tha-file}

!! laser-trong.png | Kéo file hoặc cả thư mục vào khung này
cat 208 0 1158 697

App đọc DXF, DWG, SVG, PDF, AI. Thả nhiều file một lúc cũng được. Chép file trong Zalo hay thư mục rồi bấm ((Ctrl+V)) cũng vào.

Ảnh chụp, JPG, PNG không cắt được vì không có nét vẽ. Xin khách file vẽ, hoặc vẽ lại theo ảnh.

### Đặt tên file để app tự điền {#ten-file}

App đoán vật liệu, độ dày, số lượng từ tên file. Ví dụ `mặt bích inox304 3mm x10.dxf` thành inox 304, dày 3 mm, 10 cái. Các chữ `sl4`, `10 cái`, `dày 5` cũng hiểu. App chỉ đoán, ô đoán được tô vàng để xem lại.

## 2. Xem lại từng dòng {#xem-lai}

!! laser-file.png | Mỗi hình trong file thành một dòng
1 226 242
2 389 149
3 228 607
4 1009 593
5 1009 250

1. Mỗi dòng có hình, cỡ, mét cắt, số lỗ đột, cân nặng. Ô tô vàng là app đoán theo tên file. Chữ cam dưới tên là chỗ cần xem trong file.
2. Chọn một hay nhiều dòng rồi đổi vật liệu, độ dày, số lượng ở hàng này. Giữ ((Ctrl)) hoặc ((Shift)) để chọn nhiều dòng.
3. Các điều cần để ý trước khi báo giá. Bấm vào để đọc hết.
4. Việc tiếp theo. [[Tới dòng còn thiếu]] nhảy tới dòng chưa có vật liệu. [[Đúng hết]] nhận mọi ô app đoán.
5. Tên khách, hẹn giao, cách tính tiền tấm, chiết khấu, [[Lấy gấp]].

Khách gửi số lượng trong Excel: chép hai cột tên và số lượng, rồi bấm [[Dán số lượng từ Excel]]. Tên trong Excel phải giống tên file.

>! Dòng báo sai cỡ, nét hở hay hình đè nhau thì giá đang sai theo. Mở [[Soi file]] xử lý trước. Xem [Soi file lỗi](soi-file.html).

## 3. Chọn cách tính tiền tấm {#tien-tam}

| Chọn | Khách trả | Tấm thừa |
|---|---|---|
| [[Khách trả nguyên tấm]] | Tiền các tấm phải mở ra | Ghi rõ với khách là của ai. App đề nghị cất kho, bỏ dấu nếu trả khách |
| [[Khách trả phần dùng]] | Diện tích chi tiết cộng phần trăm hao hụt trong bảng giá | Vào kho xưởng |
| [[Khách mang tấm đến]] | Chỉ tiền cắt | Trả khách, không nhập kho |

Tiền cắt bằng mét cắt nhân giá mỗi mét, cộng số lỗ đột nhân giá mỗi lỗ. Hai giá này nằm ở [Bảng giá, thẻ Giá cắt laser](bang-gia.html#gia-cat).

Chấn, sơn, vận chuyển: bấm [[Thêm việc khác]].

## 4. Xếp tấm {#xep-tam}

!! laser-tam.png | Thẻ Tấm cắt sau khi xếp
1 228 138
2 774 138
3 219 655
4 1009 593

1. Xem từng tấm. App ghi khổ tấm, số chi tiết, mét cắt, số lỗ đột.
2. [[Khổ nào lợi thì lấy]], hoặc chọn đúng khổ tấm xưởng đang có.
3. Tấm thừa sẽ cất kho. Bỏ dấu nếu không giữ.
4. Xếp xong thì [[Lưu và in báo giá]].

>i Đơn nhỏ mà khách trả nguyên tấm thì báo giá rất cao. Đổi sang [[Khách trả phần dùng]], hoặc gom vài đơn cùng vật liệu rồi cắt chung.

## 5. Gửi báo giá {#gui}

- [[Lưu và in báo giá]] mở file PDF có hình từng chi tiết.
- [[Chép tin nhắn]] chép tin ngắn có tổng tiền để dán vào Zalo.
- [[Chỉ lưu]] khi chưa cần in.

Đóng app giữa chừng không mất: lần sau mở trang này, báo giá đang làm dở hiện lại.

## 6. Khách chốt thì xuất file {#xuat}

!! laser-xuat-file.png | Chọn máy cho từng vật liệu
1 280 113
2 24 364
3 20 409
4 535 536

1. Dạng file cho máy cắt vật liệu này. Dòng chữ nhỏ ghi dạng đó dùng cho phần mềm nào. Bàn máy dài theo trục Y thì tích [[Cạnh dài tấm nằm dọc theo trục Y]].
2. Thư mục hoặc USB.
3. In kèm phiếu cắt: hình từng tấm có đánh số, để thợ đứng máy đánh dấu.
4. [[Xuất file]]. Đơn chuyển sang [[Đang làm]].

Đọc [Mở file trên máy](may-cat.html) trước lần cắt đầu. Cắt xong bấm [[Đã cắt xong]] để tấm thừa vào kho.
