# Prompt 09. Giọng máy tiếng Việt

**Mục tiêu:** đọc cả video bằng giọng máy khi không tiện thu, không đọc lại phần đã có.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/07` mục 4, `docs/04` dòng 09, `docs/schema/09-giong-may.sql`. Mở lại trang REST của Azure Speech để lấy đúng tên định dạng âm thanh.

## Việc cần làm

1. `Services/Voice/ITtsProvider`: `ListVoicesAsync`, `SynthesizeAsync(text, voice, rate)`. Bản Azure dùng `HttpClient`, khóa `AZURE_SPEECH_KEY`, vùng `AZURE_SPEECH_REGION`.
2. Danh sách giọng lấy từ Azure, lọc `vi-VN`, nhớ 24 giờ. Không ghi cứng tên giọng.
3. SSML tạo bằng `XmlWriter` hoặc `XElement`, không ghép chuỗi, để dấu `&`, `<` trong lời không làm hỏng.
4. Migration thêm cột giọng vào `channels` và bảng `tts_usage`. Cộng số ký tự ngay sau mỗi lần gọi thành công, bằng `INSERT ... ON CONFLICT DO UPDATE`.
5. Việc `SynthesizeVoice` cho từng cảnh. Kết quả là một lần thu với `origin = Tts`, `voice_name` gồm giọng và tốc độ. Cảnh đã có lần thu cùng lời, cùng giọng, cùng tốc độ thì chọn lại lần đó.
6. Không thay giọng người thật: `sceneIds` để trống thì chỉ đọc cảnh chưa có giọng. Muốn đọc đè phải chỉ rõ cảnh.
7. Con số trong lời: thêm hàm thay dấu chấm hàng nghìn trước khi gửi đi ("13.560" thành "13560"), giữ nguyên lời hiển thị và phụ đề.
8. Giao diện: chọn giọng, tốc độ, nghe thử một câu trong Thiết lập. Nút "Đọc các cảnh còn thiếu" ở màn Kịch bản. Hiện ký tự đã dùng trong tháng.
9. Lỗi 401 báo "Khóa Azure không đúng hoặc sai vùng", 429 thì thử lại sau.

**Không làm:** nhân bản giọng, giọng của nhà cung cấp thứ hai.

## Tự kiểm tra

1. Test với máy chủ giả: SSML đúng khi lời chứa `&`, `<`, dấu nháy và dấu tiếng Việt.
2. Test: gọi hai lần cùng lời chỉ gọi Azure một lần.
3. Test: cảnh đã có giọng thu thật không bị đổi khi đọc cả video.
4. Test: 10 lần gọi song song cộng đúng số ký tự.
5. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Chọn gói F0 khi tạo tài nguyên Azure. Đọc cả video "Đà điểu có vùi đầu xuống cát không?", nghe xem số và tên riêng có đúng không.
