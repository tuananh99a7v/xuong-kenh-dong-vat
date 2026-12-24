# Prompt 13. Nối tài khoản YouTube

**Mục tiêu:** app được phép đăng và đọc số liệu kênh YouTube của bạn, khóa giữ an toàn và tự gia hạn.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/07` mục 1, `docs/08` mục 4, `docs/04` dòng 13, `docs/schema/13-noi-tai-khoan.sql`, `docs/ma-mau/BaoVe.cs` (lớp `Pkce`). Mở lại trang OAuth của Google cho ứng dụng máy chủ web.

**Bạn chuẩn bị:** project Google Cloud kiểu Personal bằng đúng tài khoản Google giữ kênh, bật YouTube Data API v3 và YouTube Analytics API, tạo OAuth client loại Web với địa chỉ gọi về `http://localhost:8080/api/accounts/youTube/callback`. Điền `GOOGLE_CLIENT_ID`, `GOOGLE_CLIENT_SECRET` vào `.env`.

## Việc cần làm

1. Bảng `connected_accounts`, migration. `TokenVault` mã hóa và giải mã bằng Data Protection, mục đích `"platform-tokens"`. Token không bao giờ nằm trong DTO hay log.
2. `Services/Platforms/IPlatformAuth` để prompt 15 thêm TikTok. Bản Google: `access_type=offline`, `prompt=consent`, PKCE S256, ba quyền ở `docs/07` mục 1.
3. `connect` tạo `state` và mã PKCE, giữ trong cookie mã hóa 10 phút, rồi chuyển hướng. `callback` so `state`, đổi mã lấy khóa, kiểm tra người dùng có tích đủ ba quyền không. Thiếu quyền nào thì nói quyền đó.
4. Gọi `channels.list?mine=true` lấy tên và mã kênh. Không có kênh nào thì báo rõ, không lưu.
5. `GetAccessTokenAsync(account)`: còn dưới 5 phút thì gia hạn. Khóa theo tài khoản bằng `pg_advisory_xact_lock` để `api` và `worker` không cùng gia hạn. Gặp `invalid_grant` thì đổi sang `NeedsLogin`.
6. Việc `RefreshTokens` mỗi ngày 04:00.
7. `DELETE /api/accounts/{id}`: gọi thu hồi ở Google, lỗi cũng vẫn xóa khóa trong app.
8. Giao diện: mục Tài khoản trong Thiết lập. Nút Nối chỉ bật khi đang mở bằng `localhost`; mở từ điện thoại thì ghi "Nối tài khoản trên máy tính, tại http://localhost:8080".
9. Ghi `audit_log` khi nối và ngắt.

**Không làm:** đăng video.

## Tự kiểm tra

1. Test với máy chủ Google giả: nối thành công; `state` sai trả 400; thiếu quyền báo đúng quyền thiếu.
2. Test: 10 lệnh cùng cần khóa sắp hết hạn chỉ gia hạn một lần.
3. Test: đọc thẳng database không thấy token ở dạng chữ thường; tìm trong log không có token, `code=` hay client secret.
4. Test: `invalid_grant` đổi trạng thái và giao diện hiện "Nối lại".
5. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Bấm Nối YouTube, chọn đúng kênh. Tên kênh hiện trong app. Kênh thuộc Brand Account mà bị chặn thì báo trợ lý ghi vào nhật ký, rồi tạo project kiểu External theo `docs/07` mục 1.
