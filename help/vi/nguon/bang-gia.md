Tên: Bảng giá và lãi lỗ
Ngắn: Bảng giá và lãi lỗ
Tóm: Sửa giá theo xưởng, thử ngay trên một biển mẫu, hiểu lãi lỗ tính từ đâu.

!! bang-gia-sua.png | Trang Bảng giá, đang sửa giá một tấm
1 240 186
2 240 234
3 709 617
4 1060 180
5 1206 34
6 1115 102
7 886 34

1. Bảy nhóm giá: [[Tấm]], [[Thành chữ]], [[LED và nguồn]], [[Công thợ]], [[Giá bán biển]], [[Giá cắt laser]], [[Chung]].
2. Tìm dòng, [[Thêm dòng]], [[Xoá dòng]].
3. Bấm đúp vào ô để sửa. Gõ `1100000`, `1.1tr` hay `250k` đều được. Gõ sai thì app báo đỏ và giữ giá cũ.
4. [[Tính thử]]: một biển mẫu đổi giá ngay khi sửa, kèm giá trước đó.
5. [[Lưu bảng giá]]. Chưa lưu thì đơn vẫn dùng giá cũ.
6. Giá đã đúng của xưởng thì bấm [[Đây là giá của xưởng em]].
7. [[Nhập từ Excel]], [[Xuất ra Excel]]: sửa nhiều dòng thì làm trong Excel nhanh hơn.

## Sửa gì trước {#sua-truoc}

Không cần sửa hết trong một buổi. Theo thứ tự này:

1. [[Tấm]]: các loại tấm xưởng hay mua. Kim loại mua theo cân thì điền [[Giá mỗi kg]], để trống [[Giá một tấm]].
2. [[Giá bán biển]]: giá đang báo khách. Cách nào xưởng không dùng thì để trống.
3. [[Giá cắt laser]]: giá mỗi mét và mỗi lỗ, theo độ dày.
4. [[Chung]]: đơn nhỏ nhất, lấy gấp, chi phí chung, lãi mong muốn.
5. [[Công thợ]] và [[LED và nguồn]]: để lãi tính sát hơn.

## Giá bán biển {#gia-ban}

!! bang-gia-ban.png | Mỗi kiểu chữ có giá theo m², theo cm cao và theo chữ
cat 224 140 812 545

Xưởng mỗi nơi tính một kiểu, nên app tính mọi cách đã điền và đặt cạnh nhau:

| Cách | Tính |
|---|---|
| [[Theo m²]] | Dài nhân cao của cả cụm chữ |
| [[Theo cm cao]] | Cộng chiều cao mọi chữ, nhân giá mỗi cm |
| [[Theo chữ]] | Giá mỗi chữ theo bậc chiều cao |
| [[Mặt và thành]] | Diện tích mặt cộng diện tích thành |
| [[Vốn cộng lãi]] | Giá vốn cộng mức lãi mong muốn |

App chọn sẵn cách nằm giữa trong các cách đạt mức lãi mong muốn. Bấm cách khác là đổi.

[[Bán khách lẻ]] và [[Bán thợ]] là hai bảng riêng.

## Giá cắt laser {#gia-cat}

Mỗi dòng là một vật liệu ở một độ dày. Độ dày nằm giữa hai dòng thì app lấy giá ở giữa và báo để xem lại. Cột tốc độ chỉ dùng để ước giờ máy, tính lãi. Chưa biết thì để trống.

## Lãi lỗ tính thế nào {#lai-lo}

!! gia-von.png | Bấm Xem giá vốn trong trang Làm biển

- Đã xếp tấm: tiền tấm là các tấm phải mở ra, trừ tấm thừa cất lại kho.
- Chưa xếp tấm: tiền tấm là số ước theo diện tích cộng hao hụt. Xếp tấm xong mới đúng.
- Chi phí chung là phần trăm trên các khoản phía trên: thuê xưởng, điện, hao máy.
- Lãi bằng giá bán trước thuế trừ giá vốn. Phần trăm lãi tính trên giá bán.

>! Lãi chỉ đúng khi giá tấm, công thợ và chi phí chung là số thật của xưởng. Số mẫu của chi phí chung, hao hụt và lãi mong muốn là số tạm, không lấy từ xưởng nào.

Thiếu giá nào thì app ghi "chưa tính đủ vốn". Bổ sung giá đó trong bảng.

## Bỏ dòng "giá mẫu" trên báo giá {#xac-nhan}

Sửa xong thì bấm [[Đây là giá của xưởng em]], rồi [[Đúng, lưu lại]]. Từ đó báo giá không còn ghi giá mẫu.

## Sửa bằng Excel {#excel}

1. [[Xuất ra Excel]], mở file, sửa số.
2. Giữ nguyên dòng tiêu đề và cột mã.
3. Lưu và đóng file trong Excel, rồi [[Nhập từ Excel]].
4. Có ô sai thì app liệt kê từng ô, chưa đổi gì trong bảng giá.
5. Xem lại rồi bấm [[Lưu bảng giá]].
