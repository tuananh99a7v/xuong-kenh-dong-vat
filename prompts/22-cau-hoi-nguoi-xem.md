# Prompt 22. Câu hỏi của người xem

**Mục tiêu:** câu hỏi hay trong bình luận YouTube thành ý tưởng mới bằng một lần bấm.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/08` mục 6, `docs/04` dòng 22, `docs/schema/22-binh-luan.sql`. Mở lại trang `commentThreads.list` của YouTube.

## Việc cần làm

1. Bảng `viewer_questions`, migration.
2. Việc `SyncQuestions` mỗi ngày 05:30 và khi bấm đồng bộ: lấy tối đa 100 bình luận gốc mới nhất của mỗi video đăng trong 30 ngày. Dừng khi gặp bình luận đã có.
3. Lọc câu hỏi bằng quy tắc, không dùng AI: có dấu hỏi, hoặc có từ để hỏi (sao, tại sao, vì sao, bao nhiêu, thế nào, con gì, có phải), dài từ 10 đến 300 ký tự, không chứa link. Chỉ lưu câu qua được bộ lọc.
4. Không lưu tên, ảnh hay mã người bình luận.
5. Bình luận đã bị xóa trên YouTube, thấy khi đồng bộ lại, thì xóa trong app nếu chưa thành ý tưởng. Dòng quá 30 ngày thì hỏi lại hoặc xóa.
6. Trang Ý tưởng có thẻ Người xem hỏi, xếp theo lượt thích, có Ẩn và "Làm thành ý tưởng". Ý mới có `origin = Me`, `is_checked = false`, câu hỏi nằm ở `hook`, loài lấy theo video.
7. Chữ bình luận hiển thị dạng chữ thường, không dựng HTML. Đưa vào câu lệnh Claude thì nằm trong thẻ dữ liệu.

**Không làm:** trả lời bình luận. Lấy bình luận TikTok.

## Tự kiểm tra

1. Test bộ lọc với 20 câu tiếng Việt có dấu, không dấu và viết tắt, ghi rõ câu nào phải qua.
2. Test: bình luận chứa thẻ HTML hiện nguyên chữ.
3. Test: đồng bộ hai lần không trùng dòng. Video tắt bình luận (403) không làm việc bị lỗi.
4. Test: hỏi kênh A không ra câu hỏi của kênh B.
5. Test: ý tạo từ câu hỏi bị đánh dấu chưa kiểm tra nguồn.
6. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Để lại một bình luận có câu hỏi dưới video của bạn, bấm đồng bộ, biến nó thành ý tưởng.
