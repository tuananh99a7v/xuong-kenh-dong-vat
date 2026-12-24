# Prompt 05. Thu giọng từng cảnh

**Mục tiêu:** đọc kịch bản theo máy nhắc chữ và thu thành giọng của từng cảnh.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/05` mục 2 và 3, `docs/06` mục 4, `docs/04` dòng 05 và mục 3, `docs/schema/05-giong-doc.sql`, `docs/ma-mau/DungVideo.cs` (hàm `NormalizeVoice`), `frontend/src/app/shared/teleprompter.ts`.

## Việc cần làm

1. Bảng `voice_takes`, migration.
2. Chép `docs/ma-mau/DungVideo.cs` và `PhuDe.cs` vào `Services/Render/`, đổi tên tệp theo tên lớp. Bước này chỉ dùng `NormalizeVoice`.
3. `POST /api/videos/{id}/scenes/{sceneId}/voice`: nhận tệp, `narration` là lời lúc thu, `origin` là `recording` hoặc `upload`. Tạo `media_assets` loại `Audio`, tạo lần thu và chọn luôn lần mới. `narration_hash` là SHA-256 của lời đã bỏ khoảng trắng thừa.
4. `ProcessMedia` với tệp giọng: chuẩn hóa thành WAV 48 kHz một kênh, đo lại độ dài. Giọng ngắn hơn 0,3 giây sau khi cắt khoảng lặng thì `Failed` với câu "Không nghe thấy tiếng, bạn thu lại nhé".
5. Các đường dẫn chọn, xóa, đọc. `IsStale` là khi băm khác lời hiện tại của cảnh. Xóa lần đang chọn, hoặc lần vừa thu bị `Failed`, thì chọn lần sẵn sàng gần nhất còn lại. `DELETE /api/media/{id}` trả 409 khi tệp đang là giọng của video nào.
6. Giao diện: `shared/voice-recorder.ts` dùng `MediaRecorder`, chọn `audio/webm;codecs=opus`, không được thì `audio/mp4`. Xin micro với `echoCancellation`, `noiseSuppression` bật.
7. Máy nhắc chữ thêm chế độ thu theo `docs/05` mục 3. Thu xong đẩy lên nền, người dùng đọc tiếp cảnh sau ngay.
8. Mất mạng khi đẩy lên thì giữ tệp trong bộ nhớ, hiện "Chưa gửi được 2 cảnh, bấm để gửi lại", và chặn đóng trang bằng `beforeunload`.
9. Màn Kịch bản: dòng trạng thái giọng ở mỗi cảnh, nghe được tại chỗ, tổng thời lượng thật của cả video khi đủ giọng.

**Không làm:** giọng máy (09), phụ đề, dựng video.

## Tự kiểm tra

1. Test: tệp âm thanh có 1 giây lặng hai đầu, sau chuẩn hóa ngắn lại đúng khoảng đó, sai số 0,2 giây.
2. Test: thu hai lần thì lần sau được chọn; chọn lại lần đầu thì chỉ còn một lần được chọn.
3. Test: sửa lời đọc thì `isStale` thành `true`; sửa lại như cũ thì về `false`.
4. Test: tệp chỉ có im lặng trả lỗi dễ hiểu, và lần thu tốt trước đó được chọn lại.
5. Test giao diện: giả `MediaRecorder`, đi hết 3 cảnh, đúng 3 lần gửi đúng mã cảnh.
6. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Mở video "Bạch tuộc có ba trái tim" trên máy tính, thu cả 7 cảnh. Nghe lại từng cảnh, thử sửa một câu và xem cảnh báo.
