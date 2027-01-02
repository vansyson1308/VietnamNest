# Đóng gói và cấp khoá để bán

Dành cho chủ sản phẩm. Phần kỹ thuật của việc dựng bộ cài nằm ở [releasing.md](releasing.md).

## Trước khi bán đơn đầu tiên

Điền trong `src/OpenNest/Product/ProductInfo.cs`:

| Chỗ điền | Để trống thì sao |
|---|---|
| `SupportPhone`, `SupportEmail` | Hộp Giới thiệu không hiện dòng "Cần giúp" |
| `UpdateFeedUrl`, `DownloadPageUrl` (điền cả hai) | App không bao giờ tìm bản mới, không hiện lệnh cập nhật |

Dòng ghi công OpenNest và file `LICENSE` phải giữ nguyên trong mọi bản. Đó là điều kiện duy nhất của giấy phép MIT.
Muốn thêm dòng bản quyền của mình thì viết bên dưới, không thay dòng cũ.

Bộ cài chưa ký số. Windows sẽ hiện "Windows protected your PC", khách bấm **More info**, rồi **Run anyway**. Muốn hết
cảnh báo thì mua chứng thư ký mã (xem nghiên cứu về điều kiện bán). Gửi kèm dòng SHA-256 trong `SHA256.txt` để khách
kiểm đúng file.

## Ba chế độ của app

| Bộ cài | Khách thấy gì |
|---|---|
| Không có khoá công khai | **Bản thử nghiệm**: đủ chức năng, không giới hạn ngày. Dùng để cho xưởng chạy thử |
| Có khoá công khai, chưa nhập khoá | Dùng thử đủ chức năng 30 ngày, đếm từ lần mở đầu |
| Có khoá công khai, đã nhập khoá | Đã có bản quyền, ghi tên xưởng trong hộp Giới thiệu |

Hết 30 ngày, app chỉ chặn **tạo đơn mới** và **xuất file cắt**. Đơn cũ vẫn mở, in, sao lưu được: dữ liệu là của xưởng.

Khoá kiểm ngay trên máy khách, không gọi mạng, không gửi gì đi đâu.

## Tạo cặp khoá, làm một lần

1. Lấy `CapKhoa.exe`: vào tab Actions trên GitHub, mở lần chạy **Installer** mới nhất, tải `CapKhoa-cho-nguoi-ban`.
   Hoặc dựng lấy: `dotnet run --project tools/VietnamNest.KeyMaker`.
2. Mở `CapKhoa.exe`, đặt mật khẩu. Công cụ tạo thư mục `VietnamNest-khoa-ban-hang` trong thư mục người dùng:

| File | Làm gì |
|---|---|
| `khoa-rieng.pem` | **Giữ kín.** Chép thêm một bản ra USB. Mất file hoặc quên mật khẩu là không cấp thêm khoá được; lộ cả hai là người khác cấp được khoá |
| `khoa-cong-khai.txt` | Đưa vào lúc dựng bộ cài. Không cần giấu |
| `khoa-da-cap.csv` | Danh sách khoá đã cấp, mở bằng Excel |

Không đưa `khoa-rieng.pem` lên GitHub, Zalo hay email. Repo đã chặn sẵn tên file này.

3. Đưa khoá công khai vào bộ cài, chọn một cách:
   - Trên GitHub: Settings > Secrets and variables > Actions > **Variables** > New repository variable, tên
     `VIETNAMNEST_LICENSE_PUBLIC_KEY`, giá trị là dòng trong `khoa-cong-khai.txt`. Rồi chạy workflow **Installer**.
   - Trên máy mình: `./scripts/Publish-Windows.ps1 -LicensePublicKey (Get-Content khoa-cong-khai.txt)`.

Đổi cặp khoá khác thì mọi khoá đã bán ngừng chạy ở bản app mới. Chỉ làm khi khoá riêng bị lộ.

## Bán cho một xưởng

1. Xưởng cài app, mở **Giới thiệu**, gửi **mã máy** (8 chữ, dạng `7K2M-9QXA`). Nhiều máy thì gửi đủ mã.
2. Mở `CapKhoa.exe`, chọn 1, điền tên xưởng, số máy, mã máy, mật khẩu.
3. Gửi cả dòng `VN1-...` cho xưởng qua Zalo. Xưởng bấm **Nhập khoá bản quyền**, dán vào. Zalo có xuống dòng cũng nhận.

Để trống mã máy thì khoá chạy trên mọi máy, nên xưởng có thể đưa cho người khác. Chỉ làm vậy với khách tin được.

| Khách gặp | Làm gì |
|---|---|
| Cài lại Windows, đổi máy | Mã máy đổi. Xin mã mới, cấp khoá mới |
| Mua thêm máy | Cấp khoá mới ghi đủ mã cũ và mới |
| "Khoá không đúng hoặc chép thiếu chữ" | Chép lại cả dòng, bắt đầu bằng `VN1-` |
| App báo hết hạn dù mới cài | Đồng hồ máy từng bị để sai ngày. Cấp khoá, hoặc xoá `%APPDATA%\VietnamNest\ban-quyen.json` |

## Khoá này chặn được gì

Chặn việc chép app từ xưởng này sang xưởng kia. Không chặn được người biết lập trình cố tình phá: app chạy trên máy họ,
và mã nguồn gốc là mã mở. Xoá file `ban-quyen.json` cũng làm dùng thử đếm lại từ đầu. Muốn chặt hơn thì cần máy chủ,
đổi lại app không còn chạy được khi mất mạng.

Repo này đang công khai. Ai cũng dựng lại được bản không giới hạn từ mã nguồn. Trước khi bán thật, cân nhắc chuyển repo
sang riêng tư (giấy phép MIT của OpenNest cho phép).

## Khi khách báo lỗi

Xin khách mở **Giới thiệu > Mở thư mục nhật ký** và gửi file `loi-<ngày>.txt` mới nhất. File có phiên bản app, bản
Windows và nội dung lỗi, có thể kèm đường dẫn file trên máy khách. App không tự gửi file này đi đâu.

Nghi máy khách thiếu gì đó thì nhờ khách chạy, rồi gửi `C:\thu\ket-qua.txt`:

```
%LOCALAPPDATA%\VietnamNest\current\VietnamNest.exe --tu-kiem C:\thu
```

Dữ liệu của xưởng ở `%APPDATA%\VietnamNest`. Gỡ app không xoá thư mục này; cài lại là thấy đơn cũ.
