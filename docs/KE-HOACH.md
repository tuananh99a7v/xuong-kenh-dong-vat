# Kế hoạch

23 prompt, chia 6 giai đoạn. Hết giai đoạn nào cũng có bản chạy được, dừng ở đó vẫn dùng tốt.

| Giai đoạn | Prompt | Xong thì có | Cần khóa gì |
| --- | --- | --- | --- |
| 1. Ra video | 01 đến 07 | Từ kịch bản tới MP4 dọc có giọng bạn và phụ đề | Không |
| 2. Đỡ tay | 08, 09 | Tìm cảnh và lấy giấy phép trong app, giọng máy | Pexels, Pixabay, Azure |
| 3. Điện thoại | 10 đến 12 | Đăng nhập, thu giọng và gửi sang TikTok từ điện thoại, sao lưu đêm | Tailscale |
| 4. Đăng | 13 đến 15 | Hẹn giờ YouTube, thử nháp TikTok | Google, TikTok |
| 5. Đúng sự thật | 16 đến 18 | Loài đã đối chiếu, từng câu có câu trích | Không bắt buộc |
| 6. Học từ số liệu | 19 đến 23 | Số liệu tự về, báo cáo tuần, loạt video, câu hỏi người xem | Dùng lại Google |

## Thứ tự phụ thuộc

- 01 đến 07 làm đúng thứ tự.
- Sau 07, giai đoạn 2 và giai đoạn 5 đổi chỗ cho nhau được. Riêng 18 cần 17.
- 10 phải xong trước 11, 13 và 14.
- 13 cần cho 14, 19 và 22. 15 bỏ qua được.

## Danh sách

| Prompt | Việc | Tính năng |
| --- | --- | --- |
| [01](../prompts/01-chay-ban-hien-co.md) | Chạy bản hiện có, dựng lưới an toàn | |
| [02](../prompts/02-kenh-va-ma-canh.md) | Kênh và mã cảnh | TN-19 |
| [03](../prompts/03-viec-nen.md) | Việc nền có tiến độ | TN-01 |
| [04](../prompts/04-kho-tep.md) | Kho tệp | TN-02 |
| [05](../prompts/05-giong-doc.md) | Thu giọng từng cảnh | TN-03 |
| [06](../prompts/06-man-dung.md) | Màn Dựng, phụ đề | TN-04 |
| [07](../prompts/07-xuat-mp4.md) | Xuất MP4, gói dựng | TN-05, TN-09 |
| [08](../prompts/08-tim-canh.md) | Tìm cảnh miễn phí | TN-06 |
| [09](../prompts/09-giong-may.md) | Giọng máy | TN-07 |
| [10](../prompts/10-dang-nhap.md) | Đăng nhập | TN-08 |
| [11](../prompts/11-dien-thoai.md) | Điện thoại, gửi sang TikTok | TN-10 |
| [12](../prompts/12-sao-luu.md) | Sao lưu, chạy lâu dài | TN-11 |
| [13](../prompts/13-noi-youtube.md) | Nối tài khoản YouTube | TN-12 |
| [14](../prompts/14-dang-youtube.md) | Đăng và hẹn giờ YouTube | TN-12 |
| [15](../prompts/15-tiktok-nhap.md) | TikTok nháp, thử nghiệm | TN-13 |
| [16](../prompts/16-loai-vat.md) | Danh mục loài | TN-14 |
| [17](../prompts/17-so-chi-phi-ai.md) | Sổ chi phí AI | TN-15 |
| [18](../prompts/18-kiem-chung.md) | Kiểm chứng từng câu | TN-16 |
| [19](../prompts/19-so-lieu.md) | Tự lấy số liệu | TN-17 |
| [20](../prompts/20-bao-cao.md) | Báo cáo tuần | TN-18 |
| [21](../prompts/21-loat-va-nhieu-kenh.md) | Loạt video, nhiều kênh | TN-19 |
| [22](../prompts/22-cau-hoi-nguoi-xem.md) | Câu hỏi người xem | TN-20 |
| [23](../prompts/23-ra-soat-cuoi.md) | Rà soát cuối | |

## Rủi ro lớn nhất

| Rủi ro | Phát hiện ở | Cách lùi |
| --- | --- | --- |
| Bản Docker hiện có chưa từng chạy thật | 01 | Sửa ngay, chưa đụng gì khác |
| Chuyển dữ liệu cũ làm mất cảnh | 02 | Sao lưu trước, test chuyển trên bản sao |
| Google không cho kênh Brand Account ở kiểu Personal | 13 | Tạo project kiểu External |
| TikTok Sandbox không nhận bản nháp | 15 | Bỏ prompt này, dùng nút Gửi sang TikTok |
| Trang nguồn không cho máy đọc | 18 | Dán chữ của trang vào app |
