# Prompt 15. TikTok nháp (thử nghiệm)

**Mục tiêu:** thử đẩy video vào hộp thư TikTok bằng Sandbox. Bỏ qua được, vì nút Gửi sang TikTok ở prompt 11 đã đủ dùng.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/07` mục 2, `docs/schema/14-dang-video.sql`, `docs/ma-mau/BaoVe.cs` (lớp `Pkce`). Mở lại các trang TikTok trong `docs/07`, thêm trang Media Transfer Guide để lấy quy tắc chia mảnh.

**Bạn chuẩn bị:** app trên TikTok for Developers, một Sandbox có tài khoản của bạn, thêm Login Kit kiểu Desktop và Content Posting API, địa chỉ gọi về `http://localhost:8080/api/accounts/tikTok/callback`. Điền `TIKTOK_CLIENT_KEY`, `TIKTOK_CLIENT_SECRET`.

## Việc cần làm

1. **Thử trước khi xây:** viết `cong-cu/thu-tiktok.mjs`, chạy tay: đăng nhập, gọi `/v2/post/publish/inbox/video/init/` với một MP4 nhỏ, tải lên, hỏi trạng thái. Đưa tôi chạy và chờ kết quả. Sandbox từ chối thì dừng prompt ở đây, ghi mã lỗi vào nhật ký, xóa phần dở.
2. Được thì thêm bản TikTok cho `IPlatformAuth`: PKCE dạng hex, quyền `user.info.basic`, `video.upload`, `video.list`, các quyền cách nhau bằng dấu phẩy. Lưu khóa gia hạn mới sau mỗi lần gia hạn vì TikTok có thể đổi.
3. Công tắc "TikTok nháp (thử nghiệm)" trong Thiết lập, lưu ở `app_settings` với khóa `tiktok.inboxEnabled`, mặc định tắt. Đường dẫn ở `docs/04` dòng 15.
4. Việc `PublishTikTok` với `mode = inbox`: `FILE_UPLOAD`, chia mảnh đúng quy tắc, gửi `Content-Range` đúng.
5. `CheckPublication` hỏi trạng thái: `SEND_TO_USER_INBOX` thành `Inbox`, `PUBLISH_COMPLETE` thành `Published`. Quá 48 giờ vẫn ở hộp thư thì dừng hỏi.
6. Lỗi `spam_risk_too_many_pending_share` báo "Bạn đang có 5 bản nháp chưa đăng trong TikTok, đăng hoặc xóa bớt rồi thử lại".
7. Giao diện: nút "Đẩy vào hộp thư TikTok" cạnh nút Gửi sang TikTok. Nói rõ còn phải mở TikTok để đăng.

**Không làm:** Direct Post. Chèn tên app hay link vào video.

## Tự kiểm tra

1. Test với máy chủ TikTok giả: tải một mảnh, tải nhiều mảnh, khóa hết hạn giữa chừng, 5 bản chờ.
2. Test: khóa gia hạn mới được lưu và dùng ở lần sau.
3. Test: công tắc tắt thì đường dẫn từ chối và giao diện không hiện nút.
4. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Đẩy một video, mở TikTok, xem hộp thư có thông báo. Mở lên, đăng ở chế độ chỉ mình tôi.
