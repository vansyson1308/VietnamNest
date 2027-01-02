Tên: Soi file lỗi trước khi cắt
Ngắn: Soi file lỗi
Tóm: App tìm nét hở, nét trùng, sai cỡ, chữ chưa chuyển đường cong, và chỉ đúng chỗ trên hình.

Một nét hở hay hai nét đè nhau là đủ hỏng chi tiết. Mở thẻ [[Soi file]] trong trang Báo giá laser trước khi báo giá.

!! laser-soi.png | Thẻ Soi file
1 216 138
2 548 138
3 984 138
4 438 407
5 644 288
6 644 454
7 642 620

1. File đang xem.
2. [[File cần xem tiếp]]: nhảy qua các file còn lỗi, bỏ qua file sạch.
3. So [[Sau khi sửa]] với [[Như khách gửi]].
4. Vòng tròn cam chỉ chỗ lỗi.
5. Lỗi là gì và nên làm gì. Bấm vào để phóng tới chỗ đó.
6. [[Cỡ thật]]: chọn cỡ đúng, hoặc gõ bề ngang thật rồi bấm [[Chỉnh]].
7. [[Lớp nét]]: mỗi lớp là [[Cắt đứt]], [[Khắc]] hay [[Bỏ qua]].

Lăn chuột để phóng hình, giữ chuột trái và kéo để di chuyển.

## App tự sửa gì, không sửa gì {#tu-sua}

App chỉ tự sửa chỗ nhỏ và luôn ghi ra đã sửa gì.

| Lỗi | App làm gì | Việc còn lại |
|---|---|---|
| Nét hở tới 0.2 mm | Tự nối | Không |
| Nét hở lớn hơn | Chỉ ra chỗ hở, có nút nối nếu còn nhỏ | Hở lớn thì sửa trong phần mềm vẽ |
| Hai nét trùng nhau | Bỏ một nét, giá không tính hai lần | Không |
| Sai đơn vị, nhầm inch và mm | Báo và gợi ý cỡ đúng, không tự đổi | Hỏi khách một cạnh rồi chọn cỡ |
| Khung bản vẽ bao quanh chi tiết | Báo | Bấm [[Bỏ khung]] |
| Hai hình đè nhau, hình tự cắt chính nó | Báo | Sửa trong phần mềm vẽ |
| Chữ chưa chuyển đường cong | Báo, chữ đó không được cắt | Chuyển chữ rồi lưu lại file |
| Lỗ nhỏ hơn bề dày tấm | Báo dễ cháy, không rơi lõi | Khoan sau, hoặc hỏi khách |

## Chuẩn bị file trong Corel, Illustrator, AutoCAD {#chuan-bi}

**CorelDRAW**

1. Chọn hết bằng ((Ctrl+A)), chuyển chữ thành đường cong bằng ((Ctrl+Q)).
2. Xuất SVG, PDF hoặc DXF. Xuất DXF thì chọn đơn vị mm.
3. File .cdr không đọc thẳng được.

**Illustrator**

1. Chuyển chữ bằng ((Ctrl+Shift+O)).
2. Lưu .ai có tích "Create PDF Compatible File", hoặc xuất SVG.

**AutoCAD**

1. Lưu DXF bản 2000 hoặc 2004.
2. Gộp bản vẽ tham chiếu ngoài vào file, dùng lệnh Explode cho đối tượng lạ.
3. Để nét chấn, nét ghi chú ở lớp riêng, khác lớp nét cắt.

## Hỏi khách câu nào {#hoi-khach}

Chép câu này gửi khách khi file nghi sai cỡ: "Anh chị cho em xin một kích thước thật trên bản vẽ, ví dụ bề ngang cả chi tiết bao nhiêu mm."

Thiếu độ dày hay vật liệu thì hỏi luôn một lần: "Cắt vật liệu gì, dày bao nhiêu, mấy cái, tấm của bên nào."
