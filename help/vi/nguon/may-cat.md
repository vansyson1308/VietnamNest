Tên: Mở file trên máy cắt của xưởng
Ngắn: Mở file trên máy cắt
Tóm: Chọn dạng file nào, mở ra sao trong RDWorks, LightBurn, CypCut, NcStudio, Mach3, RichAuto, và phải kiểm gì trước lần cắt đầu.

>! Mọi dạng file trong trang này **chưa thử trên máy thật**. Các bước dưới đây viết theo tài liệu của hãng. Tên lệnh ở máy xưởng có thể khác tuỳ bản. Luôn cắt thử một chi tiết trên mẩu thừa, có người đứng cạnh nút dừng.

## Chọn dạng file {#chon-dang}

| Máy, phần mềm | Chọn trong app | Đuôi file |
|---|---|---|
| Laser CO2 dùng RDWorks, LaserCAD | [[DXF laser mica]] | .dxf |
| Laser dùng LightBurn | [[SVG LightBurn]], hoặc [[DXF laser mica]] | .svg, .dxf |
| Laser fiber dùng CypCut, HypCut, Weihong V15, Raytools | [[DXF laser kim loại]] | .dxf |
| Aspire, ArtCAM, máy bẻ chữ, phần mềm cũ | [[DXF R12 nét liền]] | .dxf |
| Phần mềm không nhận DXF nét liền, NcStudio mở thẳng DXF | [[DXF R12 nét rời]] | .dxf |
| CNC router dùng NcStudio | [[G-code NcStudio]] | .nc |
| CNC router dùng Mach3 | [[G-code Mach3]] | .nc |
| CNC router dùng tay cầm RichAuto A11, A15, A18 | [[G-code RichAuto]] | .nc |

Chọn một lần ở [Thông tin xưởng](bat-dau.html#thong-tin), lúc xuất vẫn đổi được. Chưa chọn thì app để: mica và gỗ ra [[DXF laser mica]], kim loại ra [[DXF laser kim loại]], formex và alu ra [[DXF R12 nét liền]].

>! Không cắt formex (nhựa PVC) bằng laser: khói độc và ăn mòn máy. Cắt bằng CNC.

### Trong file có gì {#trong-file}

- Mỗi tấm một file. Tên file ngắn, không dấu, ví dụ `03M3T01.dxf`: đơn số 03, mica 3 mm, tấm 01.
- Lớp `CAT` màu đỏ là cắt đứt. Lớp `KHAC` màu xanh dương là khắc, ví dụ dấu vị trí LED trên đáy chữ.
- Kích thước là cỡ thật, chưa bù mạch cắt. Bù trong phần mềm máy, và chỉ bù một lần.
- File G-code thì ngược lại: đường dao đã bù nửa đường kính dao. Tắt bù dao trên máy.
- Cạnh các file máy có tờ `DOC TRUOC KHI CAT.txt`. Tờ này nhắc cắt thử và ghi cách mở từng dạng file. Chép cả thư mục ra USB thì người đứng máy cũng đọc được.

## Kiểm trước lần cắt đầu {#cat-thu}

Làm một lần cho mỗi máy, và làm lại khi đổi phần mềm máy.

1. Mở file, xem cả tấm có nằm trong khổ bàn không.
2. Đo một cạnh đã biết ngay trong phần mềm. App ghi cỡ từng chi tiết trên phiếu cắt. Sai 25.4 lần là nhầm inch.
3. Đếm số chi tiết, đếm các dấu nhỏ. So với phiếu cắt.
4. Xem lỗ trong có cắt trước viền ngoài không. Viền cắt trước thì chi tiết xê dịch, lỗ lệch.
5. Chạy không tải: laser tắt tia, CNC nhấc dao cao trên tấm.
6. Cắt một chi tiết trên mẩu thừa. Đo bằng thước kẹp, ghi lại.
7. Chữ lọt lòng thì ướm thử mặt vào thành. Chật hay rộng thì chỉnh bù mạch cắt trong phần mềm máy.

## RDWorks (laser CO2, bộ Ruida) {#rdworks}

1. Xuất bằng [[DXF laser mica]].
2. Trong RDWorks xem phần cài đặt nhập file, chọn đơn vị DXF là mm.
3. Nhập file DXF.
4. Lớp đỏ: đặt tốc độ, công suất cắt. Lớp xanh dương: đặt công suất khắc nhẹ.
5. Bật cắt trong ra ngoài ("Inside to outside").
6. Bù mạch cắt thì bù ở lớp đỏ.
7. Đo một cạnh, chạy viền, cắt thử.

Nét bị hở hoặc mất cung tròn thì xuất lại bằng [[DXF R12 nét liền]]. RDWorks lưu tên file tối đa 8 ký tự, tên file của app đã ngắn sẵn.

## LightBurn {#lightburn}

1. Xuất bằng [[SVG LightBurn]].
2. Nhập file. Nét đỏ vào lớp 02, nét xanh dương vào lớp 01.
3. Đo ngay một cạnh. Sai cỡ thì dùng [[DXF laser mica]] và chọn đơn vị mm trong cài đặt của LightBurn.
4. Giữ mục cắt hình trong trước ("Cut inner shapes first").
5. Đặt công suất, xem trước đường cắt, cắt thử.

## CypCut, HypCut (laser fiber) {#cypcut}

1. Xuất bằng [[DXF laser kim loại]].
2. Mở file. CypCut tự nối nét, tự sắp thứ tự cắt.
3. Gán lớp: `KHAC` vào lớp 15, lớp này khắc trước tiên. `CAT` vào lớp cắt của vật liệu.
4. Đếm lại các lỗ nhỏ và dấu chữ. CypCut có mục tự xoá hình nhỏ khi mở file, có thể xoá mất dấu. Tắt mục đó rồi mở lại.
5. Thêm đường vào dao và bù mạch cắt trong CypCut. File không có sẵn hai thứ này.
6. Chạy mô phỏng, đi viền, cắt thử.

Weihong V15 và Raytools XC3000 cũng mở DXF này. Cách gán lớp xem tài liệu của máy.

## Dao và Z0 cho file G-code {#dao}

Chọn một trong ba dạng G-code thì app hỏi dao lần đầu. Sửa lại bằng [[Dao và tốc độ...]].

!! dao-cat.png | Dao cắt: phải tự chọn chỗ đặt Z0
1 32 100
2 32 179
3 32 258
4 32 337
5 462 470

1. Thợ đặt Z0 ở [[Mặt trên tấm]] hay [[Mặt bàn máy]]. App không chọn sẵn, vì chọn sai là dao cắm vào bàn.
2. Độ dày tấm, đường kính dao, cắt quá đáy bao nhiêu.
3. Sâu mỗi lớp, tốc độ cắt, tốc độ xuống dao.
4. Vòng quay, số cầu nối giữ chi tiết, độ cao nhấc dao.
5. [[Xong]].

Số có sẵn là để bắt đầu thử với dao 3.175 mm trên máy 1325 nhẹ:

| Vật liệu | Sâu mỗi lớp | Tốc độ cắt | Vòng quay |
|---|---|---|---|
| Mica | 1 mm | 1000 mm/phút | 18000 |
| Formex | 2.5 mm | 1600 mm/phút | 16000 |
| Alu | 1.7 mm | 1100 mm/phút | 18000 |
| Gỗ, MDF | 1.5 mm | 1500 mm/phút | 18000 |

Gốc X, Y đặt ở góc dưới bên trái tấm. Lỗ nhỏ hơn dao thì app không cắt và ghi tên chi tiết để khoan sau.

## NcStudio {#ncstudio}

1. Xuất bằng [[G-code NcStudio]].
2. Chép file `.nc` vào máy, mở trong NcStudio.
3. Xem chiều trục Z: số dương phải là nhấc dao lên. Một số máy đặt ngược.
4. Đặt gốc X, Y ở góc dưới trái tấm. Đặt Z0 đúng chỗ đã chọn trong app.
5. Xem trước đường chạy, so với hình trên phiếu cắt.
6. Nâng Z0 lên cao hơn tấm vài cm, chạy không tải hết file.
7. Đặt lại Z0, cắt thử một chi tiết.

## Mach3 {#mach3}

1. Xuất bằng [[G-code Mach3]].
2. Mach3 phải đang để đơn vị mm. Để inch thì máy chạy sai 25.4 lần.
3. Nạp file, xem hình đường chạy.
4. Đặt gốc X, Y, Z, rồi chạy không tải như phần NcStudio.

## RichAuto A11, A15, A18 {#richauto}

1. Xuất bằng [[G-code RichAuto]], chép vào USB định dạng FAT32.
2. Trên tay cầm, xem máy có đang bỏ qua lệnh F và S không. Đang bỏ qua thì máy chạy theo tốc độ trên tay cầm, không theo file.
3. Tắt bù dao.
4. Đặt gốc X, Y, Z.
5. Chạy không tải, rồi cắt thử.

Máy báo vượt giới hạn thì gốc đặt sai, hoặc tấm đang nằm ngang so với bàn. Xuất lại và tích [[Cạnh dài tấm nằm dọc theo trục Y]].

## Aspire, ArtCAM, máy bẻ chữ {#aspire}

Dùng [[DXF R12 nét liền]], khi mở chọn mm. Trong Aspire hay ArtCAM, chọn nét ở lớp `CAT` rồi tạo đường dao như mọi khi. Bù dao làm ở đó.
