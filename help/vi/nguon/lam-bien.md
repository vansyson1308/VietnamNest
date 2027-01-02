Tên: Làm biển chữ nổi: từ tên biển tới file cắt
Ngắn: Làm biển chữ nổi
Tóm: Gõ tên biển, chọn kiểu chữ, xem giá và lãi, in báo giá, xuất file cắt.

Nút xanh lớn ở góc dưới bên phải luôn là việc tiếp theo: [[Xếp tấm]], [[Lưu và in báo giá]], [[Xuất file cắt]], [[Đã cắt xong]]. Cứ bấm nút đó là đi hết một đơn.

## 1. Gõ chữ, chọn kiểu {#go-chu}

!! bien.png | Trang Làm biển
1 226 171
2 226 215
3 389 215
4 226 440
5 552 118
6 1052 290
7 1052 571

1. Chữ trên biển. Thêm dòng thứ hai bằng [[Thêm dòng]].
2. Font. Danh sách chỉ hiện font đủ dấu tiếng Việt. Muốn dùng font khác thì bỏ dấu ở ô [[Chỉ hiện font đủ dấu tiếng Việt]].
3. Chiều cao chữ in hoa, không kể dấu, tính bằng mm.
4. Kiểu chữ. Hình nhỏ vẽ mặt cắt ngang: mặt, thành, đáy, đèn.
5. Các cách xem: [[Mặt trước]], [[Mặt chữ]], [[Đáy, LED]], [[Thành]], [[Tấm]].
6. Các cách tính giá, đặt cạnh nhau. Bấm vào cách muốn báo khách.
7. Việc tiếp theo.

Kéo thanh cuộn bên trái xuống để chọn màu, vật liệu, module LED, tấm nền và số bộ.

| Kiểu chữ | Dùng khi |
|---|---|
| [[Mica sáng mặt, chân formex]] | Biển trong nhà hoặc dưới mái che, cần rẻ |
| [[Mica sáng mặt, hông nhôm]] | Biển ngoài trời, mặt sáng |
| [[Inox mặt mica, lọng viền]] | Mặt sáng, viền inox, giá cao |
| [[Inox hắt chân]] | Đèn hắt ra tường, mặt chữ không sáng |
| [[Tôn hoặc inox không đèn]] | Biển đã có đèn rọi |
| [[Mica dán formex, không đèn]] | Chữ nhỏ, làm nhanh |
| [[Alu khoét, độn mica]] | Khoét chữ trên tấm alu, sáng qua mica phía sau |
| [[Chữ cắt phẳng một lớp]] | Chỉ cắt đứt từ một tấm |

### Dùng logo hoặc file có sẵn {#logo}

Bấm [[Nhập logo]], hoặc kéo file vào trang. App đọc DXF, DWG, SVG, PDF, AI. File CorelDRAW thì trong Corel xuất ra SVG hoặc PDF trước.

!! bien-logo.png | Nhập logo: gõ chiều cao thật
1 22 376
2 20 421

1. [[Cao thật cả hình]]: gõ chiều cao logo trên biển. Nhiều file không ghi cỡ thật, nên luôn kiểm ô này.
2. Tích ô này khi logo có nhiều màu dán chồng lên nhau, mỗi màu cắt riêng.

## 2. Xem chữ nào làm được {#soi-chu}

App đo từng nét và từng dấu. Chữ tô đỏ là không làm được theo kiểu đang chọn. Chữ tô cam là cần để ý. Lời giải thích nằm dưới hình.

!! bien-chon-chu.png | Bấm vào một chữ để xem số đo của chữ đó
cat 550 100 498 597
1 800 412
2 766 669

1. Bấm vào một chữ.
2. Dòng dưới cùng ghi cỡ chữ, nét hẹp nhất, số LED, mét thành, và chữ phải cao bao nhiêu thì làm được.

Gặp chữ đỏ thì có bốn cách: tăng chiều cao chữ, chọn font nét đậm hơn, dùng module LED ngắn hơn, hoặc đổi sang kiểu không đèn. Dấu quá nhỏ thì cắt dấu đặc, không lắp đèn.

## 3. Xem LED, nguồn và thành {#led}

!! bien-day-led.png | Thẻ Đáy, LED: mỗi màu là một nhánh dây
cat 550 100 498 440

Dưới hình ghi số module, số nhánh dây, tổng công suất và bộ nguồn. App chọn nguồn theo ô Tải trong bảng giá, có tính dự phòng.

!! bien-thanh.png | Thẻ Thành: chiều dài và chỗ gấp của từng dải
cat 550 100 498 420

Thẻ [[Thành]] cho biết mỗi dải dài bao nhiêu, gấp ở đâu. Phiếu sản xuất in đủ số đo này cho thợ uốn.

>i Bước LED và khe dán là số khởi đầu, chưa đo trên biển thật. Làm thử một chữ, bật đèn xem đều chưa rồi chỉnh [[Bước LED]] trong [[Chỉnh kỹ hơn]].

## 4. Chọn giá {#gia}

- Mỗi cách tính giá hiện kèm lãi. Chữ cam là lãi dưới mức xưởng muốn. Chữ đỏ là lỗ.
- [[Tự đặt giá]]: gõ giá khác. Gõ `8tr5` hay `8500000` đều được.
- [[Khách lẻ]] và [[Giá thợ]] ở hàng trên cùng đổi giữa hai bảng giá bán.
- [[Lắp đặt, khung sắt...]]: thêm khoản ngoài chữ. Ghi cả vốn của xưởng thì lãi mới đúng. Vốn không in ra.
- [[Giảm giá, VAT, hẹn giao]]: ngày hẹn giao hiện ở trang chủ khi sắp tới hạn.

>i Khách đứng cạnh thì bấm ((F8)). Giá vốn và lãi biến mất khỏi mọi trang. Bấm lại để hiện.

Xem giá vốn gồm những gì: bấm [[Xem giá vốn]], hoặc đọc [Lãi lỗ tính thế nào](bang-gia.html#lai-lo).

## 5. Xếp tấm {#xep-tam}

Bấm [[Xếp tấm]]. Máy tính xếp vài giây tới vài chục giây cho mỗi loại vật liệu.

!! bien-tam.png | Thẻ Tấm sau khi xếp xong
cat 550 100 498 440
1 905 158
2 920 300
3 963 156

1. Chọn tấm để xem. App ghi dùng bao nhiêu phần trăm tấm.
2. Phần gạch xanh là tấm thừa đủ lớn để cất. Cắt xong app đưa vào [Kho tấm thừa](kho-tam-thua.html).
3. [[Xếp lại]]: thử xếp lần nữa.

Các biển trong cùng một đơn xếp chung tấm. Trong kho có tấm thừa vừa thì app dùng tấm thừa trước.

## 6. In báo giá và phiếu {#in}

[[Lưu và in báo giá]] lưu đơn rồi mở báo giá PDF. Nút [[In]] có thêm [[Phiếu sản xuất]], [[Phiếu cắt từng tấm]], [[Phiếu giao hàng]] và [[Dưỡng lắp 1:1...]]. Xem [Đơn hàng và bản in](don-hang.html#ban-in).

[[Tin Zalo]] chép sẵn một tin ngắn có tên biển, tổng tiền và ngày giao. Mở Zalo rồi bấm ((Ctrl+V)).

## 7. Xuất file cắt {#xuat-file}

!! bien-xuat-file.png | Chọn máy cho từng vật liệu
1 280 112
2 20 177
3 24 364
4 535 495

1. Dạng file cho máy cắt vật liệu này. App nhớ cho lần sau.
2. Tích khi trên máy, cạnh dài của tấm nằm theo trục Y. Bàn 1325 thường như vậy.
3. Thư mục hoặc USB.
4. [[Xuất file]]. Cửa sổ ghi tên từng file và cách mở trên máy đó.

>! Đọc [Mở file trên máy](may-cat.html) và cắt thử một chi tiết trước khi cắt cả tấm.

## 8. Cắt xong thì báo cho app {#da-cat}

!! bien-da-cat.png | Chọn tấm thừa nào giữ lại

Bấm [[Đã cắt xong]]. Bỏ dấu ở tấm không giữ. Đơn chuyển sang [[Đã cắt]], tấm thừa vào kho kèm mã. Bấm nhầm thì bấm [[Hoàn tác]] ngay trên dòng báo.

## Chỉnh kỹ hơn {#chinh-ky}

!! bien-chinh-ky.png | Phần Chỉnh kỹ hơn, kéo xuống dưới cùng bên trái
cat 224 113 326 572

Để trống là app tự tính. Chỉ sửa khi có lý do.

| Ô | Để làm gì |
|---|---|
| [[Giãn giữa các chữ]], [[Cách dòng dưới]], [[Canh các dòng]] | Chỉnh khoảng cách chữ và dòng |
| [[Thành chữ]], [[Thành cao]] | Đổi vật liệu và chiều cao thành |
| [[Bước LED]], [[Bộ nguồn]] | Rải LED thưa hoặc dày hơn, tự chọn nguồn |
| [[Khe giữa chi tiết]], [[Chừa mép tấm]] | Khoảng cách khi xếp tấm. Để trống thì laser chừa khe bằng độ dày tấm, ít nhất 2 mm, mép 10 mm. CNC chừa khe bằng đường kính dao cộng 2 mm, mép 15 mm |
| [[Dùng tấm thừa trong kho trước]] | Bỏ dấu khi muốn cắt tấm mới |

App báo hai chữ sát hoặc chồng lên nhau thì gõ số app gợi ý vào [[Giãn giữa các chữ]] hoặc [[Cách dòng dưới]]. Hay gặp ở font đậm có dấu rộng, như chữ HỮU.

## Nhiều biển trong một đơn {#nhieu-bien}

[[Thêm biển]] mở biển mới cùng đơn. [[Nhân đôi]] chép biển đang xem để sửa. Nhiều bộ giống hệt nhau thì chỉ cần gõ số ở ô [[Số bộ giống nhau]].
