# Prompt 20. Báo cáo tuần

**Mục tiêu:** sáng thứ Hai biết tuần qua cái gì chạy tốt và tuần này nên làm gì, dựa trên số so công bằng.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/05` mục 7, `docs/04` dòng 20, `docs/schema/20-bao-cao.sql`.

## Việc cần làm

1. Bảng `weekly_reports`, migration.
2. `ReportService.SummaryAsync(channelId, ageHours)`: với mỗi video và nền tảng, lấy mốc gần `ageHours` nhất trong khoảng cộng trừ 48 giờ. Không có mốc trong khoảng đó thì video không được tính.
3. So theo nhóm động vật, kiểu nội dung, kiểu mở đầu, độ dài (dưới 30 giây, 30 đến 45, trên 45), thứ đăng. Dùng trung vị, không dùng trung bình, để một video nổi bất thường không kéo lệch. YouTube và TikTok tách riêng.
4. Nhóm dưới 5 video ghi "chưa đủ để kết luận" và không được xếp hạng.
5. Việc `WeeklyReport` chạy 07:00 mỗi ngày và tạo báo cáo của tuần trước nếu chưa có, để máy tắt sáng thứ Hai thì thứ Ba vẫn ra: số tuần trước, video tốt nhất, video tụt nhất, cảnh bị bỏ nhiều nhất, tiến độ so với lịch. Phần này chỉ dùng SQL.
6. `lessons`: khi bấm "Nhờ Claude nhận xét", gửi bảng số và danh sách tiêu đề, xin tối đa 3 nhận xét, mỗi nhận xét chỉ rõ con số và số video. Đi qua sổ chi phí, có đường chép dán. Thêm `Report` vào `AiTask`.
7. Trang `/ket-qua`: thay ba bảng hiện có bằng bản so cùng tuổi, mỗi dòng có số video. Báo cáo tuần ở dưới. `/api/stats` giữ để không vỡ test, giao diện thôi dùng.

**Không làm:** chấm điểm "khả năng viral". Dự đoán lượt xem.

## Tự kiểm tra

1. Test bằng dữ liệu tự tạo: video mới đăng 1 ngày không lọt vào bản so 7 ngày; một video 1 triệu lượt xem không làm nhóm của nó đứng đầu nếu các video còn lại thấp.
2. Test: nhóm 4 video không được xếp hạng.
3. Test: việc chạy hai lần trong một tuần chỉ có một báo cáo; lần đầu chạy vào thứ Ba vẫn có báo cáo.
4. Test: tuần không có video nào vẫn ra báo cáo dễ đọc.
5. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Đọc báo cáo tuần trên điện thoại. Đọc xong phải biết ngay tuần này làm gì, không cần mở bảng số.
