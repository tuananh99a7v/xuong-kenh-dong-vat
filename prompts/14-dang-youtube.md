# Prompt 14. Đăng và hẹn giờ YouTube

**Mục tiêu:** xác nhận một lần, video lên YouTube ở chế độ riêng tư và tự công khai đúng giờ.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/07` mục 1, `docs/05` mục 6, `docs/04` dòng 14 và mục 3, `docs/schema/14-dang-video.sql`. Mở lại trang tải lên nối tiếp và trang thuộc tính video của YouTube.

## Việc cần làm

1. Bảng `publications`, cột `video_posts.external_id`, migration.
2. `POST /api/videos/{id}/publications` kiểm tra trước khi nhận:
   - `renderId` là bản cuối của đúng video, không cũ hơn kịch bản.
   - Mục kiểm tra trước khi đăng đã tích hết.
   - Tiêu đề 1 đến 100 ký tự, mô tả tối đa 5.000 byte, không chứa `<` hay `>`.
   - `schedule` cần `publishAt` sau hiện tại ít nhất 15 phút. `now` không có `publishAt`.
   - Kênh có tài khoản YouTube đang `active`.
3. Dòng trong `publications` ghi người xác nhận và lúc xác nhận. Chỉ mục `ux_publications_active` chặn đăng trùng; trùng thì trả 409 với câu "Video này đã có lịch đăng YouTube".
4. Việc `PublishYouTube`, tải lên nối tiếp:
   - `schedule`: luôn gửi `privacyStatus = private` và `publishAt`. `now`: gửi `privacyStatus = public`.
   - Luôn gửi rõ `selfDeclaredMadeForKids`, `containsSyntheticMedia`, `hasPaidProductPlacement`, `categoryId` 15.
   - Trước khi tạo phiên, xem lại giờ hẹn. Còn dưới 5 phút hoặc đã qua thì dừng với câu "Đã qua giờ hẹn, chọn giờ mới", không tải lên.
   - Có địa chỉ phiên thì lưu mã hóa ngay. Thử lại thì hỏi đã nhận tới byte nào rồi gửi tiếp, không tạo phiên mới khi phiên cũ còn sống.
   - Lỗi không chắc chắn sau khi gửi hết tệp: hỏi trạng thái phiên trước, không tải lên lần hai.
5. Xong thì lưu mã video, link `https://www.youtube.com/shorts/{id}`, ghi `video_posts`, xếp việc `CheckPublication`. Việc này hỏi một lần rồi tự xếp một việc **mới** với `run_at` muộn hơn và `dedupe_key` có kèm số lần hỏi, vì chờ tới giờ công khai có thể mất nhiều ngày. Khi công khai thì video chuyển sang Đã đăng.
6. `cancel` theo từng trạng thái:
   - `queued`: hủy việc.
   - `uploading`, `processing`: hỏi phiên tải lên trước. YouTube đã nhận đủ tệp thì video đã tồn tại và vẫn sẽ công khai đúng giờ, nên phải xử lý như `scheduled`.
   - `scheduled`: gọi `videos.update` để về riêng tư và bỏ `publishAt`. Chỉ ghi `Canceled` sau khi YouTube xác nhận.
   - `published`: trả 422 và chỉ sang YouTube Studio.
7. Bảo vệ kết quả đã đăng:
   - Worker ghi `video_posts` thì cũng đổi `videos.updated_at`, để tab đang mở với bản cũ nhận 409 thay vì ghi đè link vừa có.
   - `VideoPost.IsEmpty` tính cả `ExternalId`. `PUT /api/videos/{id}` không bao giờ xóa hay làm trống dòng đã có `external_id`.
   - Xóa video đang có lần đăng `uploading`, `processing` hoặc `scheduled` thì trả 409: "Video này đang có lịch đăng YouTube, hủy lịch trước".
8. `POST /api/jobs/{id}/retry` và `cancel` từ chối `PublishYouTube`, `PublishTikTok`, `CheckPublication` với 422. Nếu không, người phụ có thể đăng lại qua đường này và vượt qua `ux_publications_active`.
9. `OnEndedAsync` của việc đăng chuyển lần đăng sang `Failed` kèm lý do, để đăng lại được.
10. `khoi-phuc.sh` thêm: lần đăng đang `Queued`, `Uploading`, `Processing` trong bản sao lưu thành `Failed` với câu "Khôi phục từ bản sao lưu, xem YouTube Studio trước khi đăng lại".
11. Giao diện phần YouTube theo `docs/05` mục 6. Hộp xác nhận nêu đủ: kênh nào, tiêu đề, giờ, nhãn AI, trẻ em, quảng cáo. Nút xác nhận ghi rõ việc, ví dụ "Hẹn đăng 19:00 thứ Ba 29/12".
12. Giờ đăng gợi ý lấy từ ngày đăng của video và giờ của kênh.
13. Ghi `audit_log` cho mỗi lần xác nhận và hủy.

**Không làm:** tự đăng khi tới ngày mà chưa ai xác nhận. Ảnh bìa tùy chỉnh.

## Tự kiểm tra

1. Test với máy chủ YouTube giả: tải trọn; đứt ở giữa rồi tải tiếp đúng byte; phiên hết hạn 404 thì tạo phiên mới; 5xx sau khi nhận đủ không tạo video thứ hai.
2. Test: thân yêu cầu của `schedule` luôn có `private`; không đường nào gửi thiếu `privacyStatus`.
3. Test: hai lần bấm cùng lúc chỉ một lần đăng.
4. Test: người phụ nhận 403, và không chạy lại được việc đăng qua `/api/jobs`.
5. Test: hủy khi YouTube giả đã nhận đủ tệp thì có lệnh bỏ `publishAt`; tab cũ lưu đè không làm mất link và mã video; việc bắt đầu sau giờ hẹn không tải lên.
6. Test: không có mã nào gọi địa chỉ thật của Google trong lúc chạy test.
7. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Hẹn một video sau 30 phút. Vào YouTube Studio xem đúng giờ, rồi tắt máy tính. Đúng giờ video phải tự công khai.
