# Prompt 02. Kênh và mã cảnh

**Mục tiêu:** đặt nền dữ liệu cho mọi bước sau: thiết lập một dòng thành bảng kênh, mỗi cảnh có mã riêng. Nhìn bên ngoài app gần như không đổi.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/03` mục 3 đến 5, `docs/04` mục 2 (dòng 02) và mục 4, `docs/schema/02-kenh-va-ma-canh.sql`.

## Việc cần làm

1. Chụp database trước theo `docs/BAT-DAU.md`, vì bước này đổi dữ liệu đang có.
2. Bảng `channels`, thực thể `Channel` thay `ChannelSettings`. `Video` có `ChannelId`. `Scene` có `Guid Id`.
3. Migration `ChannelsAndSceneIds` làm đúng thứ tự trong tệp SQL. Phần chuyển dữ liệu chép vào `migrationBuilder.Sql`.
4. `Scene.Copy()` tạo mã mới. `DbInitializer` sinh mã cho cảnh khi nạp `scripts.json`, và tạo một kênh nếu chưa có. `VideoFactory.Blank()`, `FromIdea()` và `AiAnswers.Script()` cũng sinh mã; cảnh Claude viết đi thẳng vào video nên quên chỗ này thì mọi cảnh chung một mã rỗng.
5. API theo `docs/04`: thêm `GET /api/channels`, `PUT /api/channels/{id}`, xóa `/api/settings`. Thêm `channelId` vào danh sách video, tạo video, xếp lịch, thống kê, `AiRequest`. `ScheduleService` và `AiPrompts` nhận kênh thay vì đọc dòng duy nhất.
6. `PUT /api/videos/{id}`: sinh mã cho cảnh có `Id` trống, trả 400 khi trùng mã.
7. Giao diện: `Store` giữ `channel` hiện tại là kênh đầu tiên. Cảnh mới tạo ở giao diện có `id` do hàm `newId()` tạo từ `crypto.getRandomValues` theo dạng UUID v4. Không dùng `crypto.randomUUID()` vì nó không có khi mở bằng địa chỉ IP không HTTPS.
8. Vòng `@for` của danh sách cảnh dùng `track scene.id` thay cho số thứ tự khi đã có mã.

**Không làm:** màn quản lý nhiều kênh. Việc đó ở prompt 21.

## Kết quả

Dữ liệu cũ còn nguyên, mọi màn chạy như trước.

## Tự kiểm tra

1. Test migration: dựng database ở migration `InitialCreate`, chèn 2 video có cảnh và 1 dòng `channel_settings`, chạy migration mới. Tên kênh giữ nguyên, thứ tự và chữ của cảnh giữ nguyên, mọi cảnh có `Id`, không mã nào trùng.
2. Test: hai video tạo từ cùng một kịch bản có mã cảnh khác nhau; kịch bản do Claude viết (đường chép dán) có mã cho từng cảnh.
3. Test: lưu video rồi đọc lại, mã cảnh không đổi.
4. `tests/api.test.mjs` cập nhật theo API mới và đạt. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Mở video bạn đã sửa ở prompt 01. Đổi thứ tự hai cảnh, thêm một cảnh, tải lại trang. Mọi thứ còn đúng.
