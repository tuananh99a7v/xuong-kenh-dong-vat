# Prompt 19. Tự lấy số liệu

**Mục tiêu:** số liệu YouTube tự về mỗi đêm, TikTok nhập nhanh, thấy được người xem bỏ đi ở cảnh nào.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/07` mục 1, `docs/04` dòng 19 và mục 4, `docs/05` mục 7, `docs/schema/19-so-lieu.sql`. Mở lại trang báo cáo kênh của YouTube Analytics.

## Việc cần làm

1. Bảng `metric_snapshots`, `retention_curves`, cột mới, chuyển số ghi tay cũ thành mốc đầu tiên.
2. `MetricsWriter` là chỗ duy nhất ghi số liệu: thêm mốc, tính `age_hours` từ `published_at`, cập nhật số mới nhất vào `video_posts`. `PUT /api/videos/{id}` thôi ghi số liệu, chỉ ghi link và giờ đăng.
   - `published_at`: YouTube lấy từ `snippet.publishedAt`. TikTok đặt bằng lúc lần đầu lưu link, sửa tay được. Thiếu giờ này thì video không vào được bản so 7 ngày ở prompt 20.
3. Việc `SyncMetrics` mỗi ngày 05:00 và khi bấm:
   - `videos.list` với `statistics`, tối đa 50 mã mỗi lần, cho lượt xem, thích, bình luận.
   - YouTube Analytics cho `engagedViews`, `averageViewPercentage`, `averageViewDuration`, `subscribersGained`, `shares`. Số này chậm 48 đến 72 giờ; chưa có thì để trống, không ghi 0.
   - Đường giữ chân từng video một, chỉ với video đăng trong 60 ngày và đã quá 3 ngày.
   - Có TikTok ở prompt 15 thì lấy thêm qua `/v2/video/query/`, tối đa 20 mã mỗi lần.
4. Video cũ dán link tay: lấy mã video từ link `youtube.com/shorts/`, `youtu.be/`, `watch?v=` để theo dõi luôn. Mã không thuộc kênh đã nối thì chỉ lấy lượt xem công khai.
5. Nhập tay cho TikTok: 4 ô lượt xem, phần trăm ở lại, lượt thích, người theo dõi mới. Mỗi lần lưu là một mốc.
6. `hook_type` chọn ở màn Kịch bản: câu hỏi, sự thật ngược, con số, cảnh lạ, lời kể.
7. Trang `/video/:id/so-lieu`: biểu đồ SVG tự vẽ, không thêm thư viện. Đường giữ chân có vạch ranh giới cảnh, tính từ cột `scenes` của bản xuất đã đăng (video dán link tay thì lấy bản cuối mới nhất trước giờ đăng), và nêu cảnh tụt nhiều nhất.

**Không làm:** đọc số liệu bằng cách cào trang. Kết luận từ một video.

## Tự kiểm tra

1. Test với máy chủ giả: Analytics trả rỗng thì các cột đó để trống; hết lượt gọi thì thử lại sau, mốc đã lấy không mất.
2. Test: chạy hai lần trong một ngày không làm sai số mới nhất.
3. Test: số ghi tay trước đây còn nguyên sau migration. Dán link TikTok thì `published_at` có giá trị và `age_hours` tính được.
4. Test: đọc đúng mã từ 5 dạng link YouTube, link lạ thì bỏ qua.
5. Test: ranh giới cảnh trên đường giữ chân khớp với bản đã đăng, kể cả khi kịch bản đã sửa sau đó.
6. Test: sửa tiêu đề video không làm mất `hookType`.
7. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Bấm Lấy số liệu ngay, so lượt xem của một video với YouTube Studio.
