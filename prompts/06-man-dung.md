# Prompt 06. Màn Dựng và phụ đề

**Mục tiêu:** gắn clip vào từng cảnh, xem được phụ đề và biết còn thiếu gì trước khi xuất.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/05` mục 4, `docs/06` mục 5 và 6, `docs/04` dòng 06 và mục 3, `docs/schema/06-ban-dung.sql`, `Services/Render/Subtitles.cs`.

## Việc cần làm

1. Bảng `scene_clips`, `edit_settings`, migration. Dòng `edit_settings` tạo khi mở màn Dựng lần đầu.
2. `Services/Render/EditPlanner.cs`: từ video, giọng đang chọn, clip và thiết lập, tính số khung mỗi cảnh, danh sách `TimedScene`, và các vấn đề. Quy tắc ở `docs/06` mục 5. Lớp này không đụng tới FFmpeg.
3. Vấn đề chia hai loại. Chặn xuất: cảnh có lời mà chưa có giọng, cảnh chưa có clip, tệp chưa sẵn sàng, điểm bắt đầu nằm sau cuối clip. Chỉ cảnh báo: lời đã đổi sau khi thu, clip ngắn hơn cảnh, clip không có giấy phép.
4. Các đường dẫn dòng 06. `PUT` clip thay toàn bộ clip của cảnh trong một giao dịch, trả lại `EditDto` mới.
5. `GET /api/videos/{id}/subtitles.srt`.
6. Giao diện `/video/:id/dung` theo `docs/05` mục 4 cho cả hai cỡ màn. Từ màn này mở Kho cảnh ở chế độ chọn clip cho một cảnh.
7. Khung xem trước: phát bản xem nhanh của clip lần lượt theo cảnh, kèm giọng của cảnh và phụ đề vẽ bằng HTML đúng vị trí tương đối. Ghi rõ "Xem gần đúng, xuất nháp để xem thật".
8. `VideoDto` có thêm `clipCredits` chỉ đọc, tính từ tác giả và giấy phép của clip đang dùng. `captionOf` và sổ nguồn cảnh gộp `credits` với `clipCredits`, bỏ dòng trùng link. `captionOf` cũng được gọi từ trang Kế hoạch, nên trường này phải có trong danh sách video.
9. `DELETE /api/media/{id}` trả 409 khi tệp đang là clip hoặc nhạc nền của video nào.
10. `Cleanup` thêm: xóa dòng `voice_takes`, `scene_clips` trỏ tới cảnh không còn, chỉ với video 7 ngày không sửa.

**Không làm:** xuất MP4 (07), tìm cảnh trên mạng (08), nút "Đúng loài" (16; trường `speciesOk` cứ lưu `false`).

## Tự kiểm tra

1. Test `Subtitles`: không cắt giữa "13.560 km"; tổng thời gian phụ đề của cảnh bằng đúng độ dài giọng; dòng nào cũng không quá 34 ký tự trừ khi một từ dài hơn.
2. Test `EditPlanner`: cảnh 2.000 ms nghỉ 250 ms ra 68 khung; cảnh không lời với hai clip 1.000 ms ra 60 khung; hai clip để trống độ dài bị từ chối.
3. Test: xóa clip khỏi cảnh rồi đọc lại, đúng thứ tự còn lại.
4. Test: hai người lưu clip của hai cảnh khác nhau cùng lúc không mất của nhau.
5. Test: xóa tệp đang dùng trả 409; dọn dẹp không đụng video vừa sửa; danh sách video có `clipCredits`.
6. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Tải vài clip bất kỳ, gắn đủ cho 7 cảnh của video bạch tuộc, bấm xem trước. Phụ đề phải chạy theo giọng bạn.
