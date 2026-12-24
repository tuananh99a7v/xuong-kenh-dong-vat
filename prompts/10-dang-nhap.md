# Prompt 10. Đăng nhập

**Mục tiêu:** khóa app lại trước khi mở ra điện thoại và trước khi giữ khóa đăng video.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/08` mục 1 đến 4, `docs/04` dòng 10 và cột Ai, `docs/schema/10-dang-nhap.sql`, `docs/ma-mau/BaoVe.cs` (lớp `SameOrigin`).

## Việc cần làm

1. Bảng `users`, `audit_log`, `app_settings`, migration. `PasswordHasher<User>` có sẵn, không thêm ASP.NET Identity đầy đủ.
2. Data Protection lưu khóa ở `du-lieu/khoa/`, đặt `SetApplicationName("xuong-kenh")`, dùng chung cho `api` và `worker`.
3. Cookie theo `docs/08` mục 2. `OnValidatePrincipal` so `session_stamp`, nhớ kết quả 1 phút.
4. `FallbackPolicy` bắt đăng nhập cho mọi đường dẫn. Mở bằng `AllowAnonymous` đúng những dòng ghi **K**. Chính sách `Owner` cho những dòng ghi **C**.
5. Chép `SameOrigin` vào `Services/Security/`, đặt thành middleware trước xác thực. Sửa `nginx.conf` sang `$http_host` và `proxy.conf.json` sang `changeOrigin: false`. Thiếu bước này thì mọi lệnh ghi từ giao diện sẽ bị 403.
6. Đọc `X-Forwarded-Proto` bằng `ForwardedHeaders`, chỉ tin mạng nội bộ của Docker, để cookie `Secure` đúng khi đi qua HTTPS.
7. Mã tạo chủ kênh: sinh khi chưa có người dùng, in một dòng log dễ thấy. Tạo chủ kênh trong một giao dịch có khóa, để hai yêu cầu cùng lúc chỉ một cái thành công.
8. Giới hạn lần đăng nhập sai bằng RateLimiter có sẵn, theo tên và theo địa chỉ.
9. Ghi `audit_log`: đăng nhập, đăng nhập sai, đổi mật khẩu, thêm và khóa người dùng.
10. Lệnh cứu khi quên mật khẩu: `dotnet XuongKenh.Api.dll dat-lai-mat-khau <tên>` hỏi mật khẩu mới từ bàn phím. Ghi cách gọi qua `docker compose exec` vào `README.md`.
11. Giao diện: trang `/dang-nhap`, chặn đường dẫn khi chưa đăng nhập, 401 giữa chừng thì đưa về đăng nhập rồi quay lại đúng chỗ, bản nháp chưa lưu vẫn còn. Trang Thiết lập có đổi mật khẩu và quản lý người dùng (chỉ chủ).
12. `tests/api.test.mjs` và test tích hợp đăng nhập trước khi chạy.

**Không làm:** đăng nhập bằng Google, quên mật khẩu qua email.

## Tự kiểm tra

1. Test duyệt mọi endpoint đã đăng ký: chưa đăng nhập chỉ đúng danh sách **K** không trả 401.
2. Test: người phụ gọi mọi đường dẫn **C** đều nhận 403.
3. Test: `Origin` lạ trả 403, `Origin: null` trả 403, đúng địa chỉ thì qua.
4. Test: đổi mật khẩu thì phiên ở máy khác hết hiệu lực trong 1 phút.
5. Test: 20 yêu cầu tạo chủ kênh cùng lúc, đúng một cái thành công.
6. Trong Docker ở cổng 8080: đăng nhập, sửa video, tải tệp, xem tiến độ SSE đều chạy.
7. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Chạy `docker compose logs api | grep "Mã tạo chủ kênh"`, tạo tài khoản, đăng xuất rồi đăng nhập lại. Mở cửa sổ ẩn danh, vào thẳng `/ke-hoach` phải bị đưa về trang đăng nhập.
