Tên: Câu hỏi hay gặp
Ngắn: Câu hỏi hay gặp
Tóm: Trả lời ngắn các câu thợ và chủ xưởng hay hỏi.

## Dùng app {#dung-app}

### Có cần CorelDRAW không? {#corel}

Không. Có file Corel thì xuất SVG, PDF hoặc DXF rồi đưa vào app. File .cdr chưa đọc thẳng được.

### Có cần mạng không? {#mang}

Không. App không tự kết nối mạng, không gửi dữ liệu của xưởng đi đâu.

### Font VNI, TCVN3 có dùng được không? {#font-cu}

Được. Gõ tên biển bằng Unicode như bình thường, app tự đổi sang mã của font cũ khi font có đủ chữ. Font không đủ dấu thì danh sách ghi rõ "thiếu dấu tiếng Việt".

### Cài font mới mà không thấy trong danh sách? {#font-moi}

Đóng app rồi mở lại. Vẫn không thấy thì bỏ dấu ở ô [[Chỉ hiện font đủ dấu tiếng Việt]].

### Khách đổi ý sau khi đã in báo giá? {#doi-y}

Mở đơn, sửa, bấm [[Lưu và in báo giá]] lại. Số đơn giữ nguyên. Muốn giữ cả hai phương án thì bấm [[Nhân bản]] trước khi sửa.

### Hai tên biển trong một đơn? {#hai-bien}

Bấm [[Thêm biển]]. Cả đơn chung một báo giá và xếp chung tấm.

### Đang làm dở mà mất điện? {#mat-dien}

App tự giữ bản đang làm. Mở lại trang Làm biển, bấm [[Làm tiếp]]. Trang Báo giá laser tự mở lại việc đang dở.

## Giá và thuế {#gia}

### Giá mẫu lấy ở đâu? {#gia-mau}

Từ giá các xưởng và nơi bán vật tư đăng trên mạng trong năm 2026. Đó là giá mời chào, mỗi nơi một khác. Chỉ dùng để xem app chạy.

### Giá theo m² và theo cm ra khác nhau nhiều, chọn cái nào? {#khac-nhau}

Khác nhau là bình thường. Chữ dài, nét mảnh thì m² thường cao hơn. Nhìn dòng lãi bên dưới mỗi cách, chọn cách còn lãi mà khách chấp nhận được.

### Xưởng không xuất hoá đơn thì sao? {#khong-vat}

Chọn [[Không tách thuế]] ở [[Thông tin xưởng]]. Đơn nào cần thuế thì đổi riêng trong [[Giảm giá, VAT, hẹn giao]].

### Giấu giá vốn khi có khách? {#giau}

Bấm ((F8)).

## Cắt và lắp {#cat}

### File cắt đã chạy thật chưa? {#da-thu}

Chưa. File đã được kiểm bằng chương trình đọc lại, chưa chạy trên máy cắt nào. Vì vậy phải làm đủ [các bước cắt thử](may-cat.html#cat-thu).

### App có bù mạch cắt không? {#bu-mach}

File DXF và SVG thì không, bù trong phần mềm máy. File G-code thì đã bù nửa đường kính dao.

### Sao app không cho máy Plasma? {#plasma}

Chưa làm.

### LED có đều sáng không? {#led-deu}

App rải theo bước LED và báo chỗ module không vừa. Số khởi đầu lấy từ tài liệu, chưa đo trên biển thật. Làm thử một chữ rồi chỉnh [[Bước LED]].

## Bản quyền {#ban-quyen}

!! gioi-thieu.png | Cửa sổ Giới thiệu, bản dùng thử
1 20 222
2 370 224
3 204 343

1. Mã máy. Gửi mã này cho nơi bán.
2. [[Nhập khoá bản quyền]]: dán cả dòng bắt đầu bằng `VN1-`. Không cần mạng.
3. [[Mở thư mục nhật ký]]: dùng khi báo lỗi.

Bản thử nghiệm không hỏi khoá và không giới hạn ngày. Bản bán cho dùng thử đủ chức năng 30 ngày. Hết hạn thì chưa tạo được đơn mới và chưa xuất được file cắt. Đơn cũ vẫn mở, in và sao lưu bình thường.

Đổi máy hoặc cài lại Windows thì mã máy đổi, xin khoá mới.

App dựa trên phần mềm mã mở OpenNest của AJ Isaacs, giấy phép MIT. Giấy phép đầy đủ nằm trong [[Giới thiệu]] > [[Giấy phép thư viện]].
