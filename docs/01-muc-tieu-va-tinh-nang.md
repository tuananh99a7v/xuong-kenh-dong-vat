# 01. Mục tiêu và tính năng

## 1. Mục tiêu

Bản hiện tại dừng ở kịch bản: thu giọng, tìm cảnh, dựng, đăng và chép số liệu vẫn làm ở app khác. Bản này đi trọn một vòng:

ý tưởng → kịch bản đúng sự thật → giọng đọc → cảnh đúng loài → video MP4 → đăng → số liệu → ý tưởng tiếp

Đo thành công bằng ba điều:

1. Từ kịch bản có sẵn tới tệp MP4 đăng được mà không mở app dựng khác.
2. Mỗi câu khẳng định trong video chỉ được về một câu trích ở nguồn.
3. Sau 10 video, app nói được nhóm và kiểu nào giữ người xem tốt hơn, kèm số video đã so.

## 2. Người dùng

Một chủ kênh, có thể mời thêm người phụ dựng. Hai vai trò: chủ (`owner`) và người phụ (`editor`).

## 3. Không làm

- Không tự đăng khi chưa có người bấm xác nhận từng video.
- Không tạo cảnh động vật bằng AI. Cảnh AI trông như thật dễ sai loài và phải gắn nhãn.
- Không tải video của kênh khác về dùng lại.
- Không hứa tự đăng công khai lên TikTok, vì TikTok không duyệt công cụ tự dùng (docs/07 mục 2).
- Không dựng nhiều lớp như CapCut. Cần cắt tinh hơn thì xuất gói dựng (TN-09).

## 4. Tính năng

Ưu tiên: P1 là phải có, P2 nên có, P3 có thì tốt. Cột cuối là prompt làm ra nó.

| Mã | Tính năng | Ưu tiên | Prompt |
| --- | --- | --- | --- |
| TN-01 | Việc nền có tiến độ, hủy được, sống sót khi tắt máy | P1 | 03 |
| TN-02 | Kho tệp: cảnh, ảnh, giọng, nhạc | P1 | 04 |
| TN-03 | Thu giọng từng cảnh theo máy nhắc chữ | P1 | 05 |
| TN-04 | Ghép clip vào cảnh, phụ đề tự khớp giọng | P1 | 06 |
| TN-05 | Xuất MP4 dọc 1080x1920 | P1 | 07 |
| TN-06 | Tìm và lấy cảnh miễn phí kèm giấy phép | P1 | 08 |
| TN-07 | Giọng máy tiếng Việt | P2 | 09 |
| TN-08 | Đăng nhập, hai vai trò | P1 | 10 |
| TN-09 | Xuất gói dựng cho CapCut | P2 | 07 |
| TN-10 | Dùng trên điện thoại qua HTTPS, gửi video sang TikTok | P1 | 11 |
| TN-11 | Sao lưu mỗi đêm, chạy lâu dài | P1 | 12 |
| TN-12 | Đăng và hẹn giờ YouTube | P1 | 13, 14 |
| TN-13 | Đẩy bản nháp vào hộp thư TikTok | P3 | 15 |
| TN-14 | Danh mục loài, cảnh báo loài dễ nhầm | P1 | 16 |
| TN-15 | Sổ chi phí AI, hạn mức tháng | P2 | 17 |
| TN-16 | Kiểm chứng từng câu với nguồn | P1 | 18 |
| TN-17 | Tự lấy số liệu, đường giữ chân | P1 | 19 |
| TN-18 | Báo cáo tuần, so video cùng tuổi | P2 | 20 |
| TN-19 | Loạt video, nhiều kênh | P2 | 02, 21 |
| TN-20 | Câu hỏi của người xem thành ý tưởng | P3 | 22 |

## 5. Tiêu chí đạt

**TN-01 Việc nền**
- Bấm một việc dài, màn hình trả lời dưới 1 giây và hiện tiến độ tự chạy.
- Tắt API giữa lúc dựng rồi bật lại: việc chạy lại trong 3 phút, không cần bấm.
- Bấm Hủy: FFmpeg dừng trong 25 giây, tệp dở bị xóa.
- Bấm hai lần liền chỉ tạo một việc.

**TN-02 Kho tệp**
- Tải lên MP4, MOV, WebM, JPG, PNG, WebP, MP3, WAV, M4A, tối đa 500 MB mỗi tệp.
- Tệp giả đuôi (ví dụ `.mp4` mà ruột là HTML) bị từ chối với lý do rõ.
- Tệp đang dùng trong video thì không xóa được, app chỉ ra video nào.

**TN-03 Giọng đọc**
- Thu từng cảnh, nghe lại, thu lại, giữ được nhiều lần thu và chọn một.
- Sửa lời đọc sau khi thu thì cảnh đó hiện "Lời đã đổi, thu lại".
- Âm lượng các cảnh đều nhau, hai đầu không còn khoảng lặng dài.

**TN-04 Ghép cảnh và phụ đề**
- Mỗi cảnh nhận một hay nhiều clip. Chỉnh được điểm bắt đầu, cách lấp khung và phần giữ lại khi cắt ngang thành dọc.
- Phụ đề lệch giọng không quá 0,3 giây ở câu đầu và câu cuối của mỗi cảnh.
- Thiếu giọng hay thiếu clip thì hiện đúng cảnh thiếu.

**TN-05 Xuất MP4**
- 1080x1920, 30 khung hình, H.264, AAC 48 kHz, âm lượng quanh -14 LUFS.
- Số khung hình của tệp đúng bằng tổng số khung các cảnh.
- Xuất nháp nhanh hơn bản cuối và có chữ "nháp" trong tên tệp.
- Sửa một cảnh rồi xuất lại thì các cảnh khác không phải dựng lại.

**TN-06 Tìm cảnh**
- Tìm một lần ra kết quả từ Pexels, Pixabay và Wikimedia Commons.
- Lấy về là có đủ tác giả, giấy phép, link gốc. Sổ nguồn cảnh và phần ghi công trong mô tả tự đầy.
- Chưa có khóa của kho nào thì kho đó hiện "Chưa có khóa", hai kho kia vẫn chạy.

**TN-07 Giọng máy**
- Đọc cả video hoặc một cảnh, chọn giọng và tốc độ theo kênh.
- Hiện số ký tự đã dùng trong tháng. Cảnh đã có giọng cùng lời, cùng giọng, cùng tốc độ thì dùng lại, không đọc lần nữa.

**TN-08 Đăng nhập**
- Lần đầu mở app phải tạo chủ kênh bằng mã in trong log của API.
- Người phụ không đăng video, không nối tài khoản, không quản lý người dùng.
- Sai mật khẩu 5 lần trong 5 phút thì phải chờ.

**TN-09 Gói dựng**
- Tệp zip có clip theo thứ tự, giọng từng cảnh, phụ đề `.srt`, kịch bản và ghi công nguồn.

**TN-10 Điện thoại**
- Mở qua HTTPS từ 4G vẫn vào được, micro và nút chia sẻ hoạt động.
- Trang Đăng có nút chép mô tả và nút gửi MP4 sang TikTok bằng bảng chia sẻ của điện thoại. Máy không hỗ trợ thì có nút tải về.

**TN-11 Sao lưu**
- Mỗi đêm có một bản database, giữ 14 bản. Có lệnh khôi phục và đã thử khôi phục.

**TN-12 YouTube**
- Tải lên ở chế độ riêng tư kèm giờ công khai. YouTube tự mở đúng giờ kể cả khi máy bạn tắt.
- Đứt mạng giữa chừng thì tải tiếp phần còn lại.
- Trước khi gửi, app hiện tiêu đề, giờ đăng, nhãn AI, nội dung cho trẻ em và chờ bấm xác nhận.

**TN-13 TikTok nháp**
- Video vào hộp thư TikTok, trạng thái đổi khi bạn đăng xong trong TikTok. Tính năng tắt mặc định.

**TN-14 Loài**
- Mỗi ý tưởng gắn một loài có tên khoa học đã đối chiếu GBIF.
- Trong màn Dựng, mỗi clip hiện loài cần có và loài dễ nhầm. Chưa bấm "Đúng loài" thì mục kiểm tra trước khi đăng chưa đạt.

**TN-15 Chi phí AI**
- Mỗi lần gọi Claude có một dòng ghi token và tiền ước tính.
- Chạm hạn mức tháng thì app chuyển về cách chép dán, không gọi API nữa.

**TN-16 Kiểm chứng**
- Mỗi câu có khẳng định nhận một kết quả: có nguồn, đúng một phần, chưa thấy nguồn, trái nguồn.
- Máy chủ tự tìm câu trích trong trang nguồn. Câu trích không có trong trang thì không được tính là có nguồn.
- Dùng được cả khi không có khóa Claude, bằng cách chép dán.

**TN-17 Số liệu**
- YouTube cập nhật mỗi đêm. TikTok nhập tay bằng 4 ô, hoặc tự lấy nếu đã nối ở prompt 15.
- Có đường giữ chân của YouTube, đánh dấu ranh giới từng cảnh trên đường đó.

**TN-18 Báo cáo**
- So các video ở cùng tuổi 7 ngày. Nhóm dưới 5 video ghi "chưa đủ để kết luận".

**TN-19 Loạt video và kênh**
- Tạo loạt, đánh số tập, câu mở và câu kết quen thuộc tự vào kịch bản mới.
- Đổi kênh thì kế hoạch, số liệu và tài khoản đổi theo. Kho ý tưởng và kho cảnh dùng chung.

**TN-20 Câu hỏi người xem**
- Lọc bình luận là câu hỏi trên YouTube, bấm một nút thành ý tưởng.
