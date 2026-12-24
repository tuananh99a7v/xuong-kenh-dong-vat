# 05. Màn hình

Giữ màu, chữ và thẻ đang có trong `frontend/src/styles.css`. Điện thoại rộng 360 đến 430 px, máy tính từ 1.100 px. Mọi nút bấm cao ít nhất 44 px trên điện thoại.

## 1. Điều hướng

- Thanh chính 4 mục: Kế hoạch, Ý tưởng, Kho cảnh, Kết quả. Trên điện thoại nằm ở đáy màn hình như hiện nay.
- Góc phải trên: tên kênh (bấm để đổi kênh, từ prompt 21), chấm báo việc đang chạy, tài khoản.
- Trang "Cảnh, luật" hiện có chuyển phần luật nền tảng sang Thiết lập, phần tìm cảnh sang Kho cảnh (prompt 08).

| Đường dẫn | Màn | Prompt |
| --- | --- | --- |
| `/ke-hoach` | Kế hoạch | có sẵn |
| `/y-tuong` | Ý tưởng, câu hỏi người xem | có sẵn, 22 |
| `/kho-canh` | Kho cảnh, tìm cảnh | 04, 08 |
| `/ket-qua` | Kết quả, báo cáo tuần | có sẵn, 20 |
| `/video/:id` | Kịch bản | có sẵn |
| `/video/:id/dung` | Dựng | 06, 07 |
| `/video/:id/dang` | Đăng | 11, 14, 15 |
| `/video/:id/so-lieu` | Số liệu | 19 |
| `/viec` | Việc đang chạy | 03 |
| `/thiet-lap` | Thiết lập | 09, 10, 12, 13, 17, 21 |
| `/dang-nhap` | Đăng nhập, tạo chủ kênh | 10 |

## 2. Kịch bản `/video/:id`

Giữ màn hiện có. Mỗi cảnh thêm một dòng trạng thái: giọng (chưa có, 3,2 giây, lời đã đổi) và clip (chưa có, 2 clip). Từ prompt 18, mỗi cảnh có thêm dấu kiểm chứng: bấm vào thấy câu trích và link nguồn.

## 3. Thu giọng (trong máy nhắc chữ)

- Toàn màn hình, lời một cảnh chữ to, nút tròn thu ở dưới, vạch âm lượng.
- Thu xong tự nghe lại được. Hai nút: Thu lại, Cảnh tiếp.
- Đếm lùi 3 giây trước khi thu. Khóa màn hình không tắt (Wake Lock).
- Không có micro hay trang không phải HTTPS thì nói lý do và đưa nút tải tệp thu sẵn.

## 4. Dựng `/video/:id/dung`

**Máy tính:** ba cột. Trái là danh sách cảnh kèm trạng thái, giữa là khung xem 9:16, phải là chỉnh cảnh đang chọn.

**Điện thoại:** khung xem ở trên, dải cảnh vuốt ngang ở giữa, phần chỉnh ở dưới.

Chỉnh một cảnh:

- Clip: thêm từ kho, kéo để đổi thứ tự, chọn điểm bắt đầu bằng thanh trượt trên bản xem nhanh.
- Lấp khung: Cắt đầy (kéo chọn phần giữ lại) hoặc Nền mờ.
- Loài cần có và loài dễ nhầm, nút "Đúng loài" (prompt 16).

Dưới cùng: nhạc nền, bật tắt phụ đề, nút Xuất nháp và Xuất bản cuối. Khung xem trước khi xuất chỉ chiếu clip theo cảnh, chưa trộn tiếng. Muốn xem đúng thì xuất nháp.

Trạng thái rỗng: "Video này chưa có giọng. Thu giọng trước để biết mỗi cảnh dài bao lâu."

## 5. Kho cảnh `/kho-canh`

- Hai thẻ: Của tôi, Tìm trên mạng.
- Tìm trên mạng: ô từ khóa gợi ý tên tiếng Anh từ loài, chọn kho, chọn dọc hoặc ngang. Mỗi kết quả hiện tên kho, tác giả, giấy phép, độ dài, nút Lấy về.
- Đang chọn clip cho một cảnh thì nút thành "Dùng cho cảnh 3".

## 6. Đăng `/video/:id/dang`

Dùng tốt nhất trên điện thoại. Từ trên xuống:

1. Danh sách kiểm tra trước khi đăng, mục nào chưa đạt thì bấm vào tới đúng chỗ sửa.
2. Bản cuối mới nhất, cảnh báo nếu kịch bản hay clip đã đổi sau lần xuất.
3. **YouTube:** tiêu đề, mô tả, giờ đăng, nhãn AI, nội dung cho trẻ em, quảng cáo. Nút "Hẹn đăng 19:00 thứ Ba" mở hộp xác nhận ghi lại đủ các mục đó.
4. **TikTok:** Chép mô tả, Gửi sang TikTok, ô dán link sau khi đăng, nút Thêm lịch nhắc (`.ics`).

## 7. Số liệu và Kết quả

- `/video/:id/so-lieu`: lượt xem theo ngày, đường giữ chân có vạch từng cảnh, 4 ô nhập tay cho TikTok.
- `/ket-qua`: so nhóm và kiểu ở tuổi 7 ngày, luôn kèm số video. Báo cáo tuần ở dưới.

## 8. Quy tắc chữ

- Nút nói việc sẽ xảy ra: "Hẹn đăng 19:00 thứ Ba", không phải "Xác nhận".
- Lỗi nói việc cần làm: "Hết chỗ trống trên ổ đĩa. Xóa bớt bản nháp trong Kho cảnh rồi xuất lại."
- Việc dài luôn có bước đang làm: "Đang dựng cảnh 3 trên 7".
