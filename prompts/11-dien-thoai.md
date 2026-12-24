# Prompt 11. Dùng trên điện thoại, gửi sang TikTok

**Mục tiêu:** mở app từ điện thoại ở bất kỳ đâu qua HTTPS, thu giọng trên điện thoại, và đăng TikTok bằng bảng chia sẻ của máy.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/07` mục 2, `docs/08` mục 8, `docs/05` mục 6, `docs/04` dòng 11.

**Bạn chuẩn bị:** Tailscale đã cài và đăng nhập trên máy tính và điện thoại.

## Việc cần làm

1. Viết `docs/HUONG-DAN-DIEN-THOAI.md`: chạy `tailscale serve 8080`, đồng ý bật chứng chỉ HTTPS khi được hỏi, mở địa chỉ `https://<tên máy>.<mạng>.ts.net` trên điện thoại. Cho xem cách chạy nền theo tài liệu của Tailscale. Không dùng Funnel.
2. Thêm `PUBLIC_URL` vào `.env.example`, dùng khi app cần tạo link đầy đủ. Kiểm tra `SameOrigin` và cookie `Secure` chạy đúng qua địa chỉ này; Tailscale gửi tới nginx bằng HTTP nên nginx phải chuyển tiếp `X-Forwarded-Proto` nhận được thay vì ghi đè bằng `$scheme`.
3. PWA tối thiểu: `manifest.webmanifest`, biểu tượng 192 và 512 lấy từ hình có sẵn, `display: standalone`. Không làm chạy ngoại tuyến.
4. Trang `/video/:id/dang` theo `docs/05` mục 6, phần TikTok và danh sách kiểm tra. Phần YouTube để trống có ghi chú "Nối YouTube ở Thiết lập" cho tới prompt 14.
5. Gửi sang TikTok:
   - Bấm lần một: tải MP4 thành `File` trong bộ nhớ, hiện tiến độ. Bấm lần hai mới gọi `navigator.share`, vì trình duyệt chỉ cho chia sẻ ngay sau một lần bấm.
   - Kiểm tra `navigator.canShare({ files })` trước. Không được thì đưa nút Tải về.
   - Chép mô tả vào bộ nhớ tạm trước khi mở bảng chia sẻ và nói rõ "Đã chép mô tả, dán vào TikTok".
   - Người dùng đóng bảng chia sẻ (`AbortError`) không phải lỗi.
6. Sau khi chia sẻ, hỏi "Đăng xong chưa?" với ô dán link. Dán link thì `video_posts.url` được ghi và video chuyển sang Đã đăng.
7. `GET /api/videos/{id}/calendar.ics`: sự kiện đúng ngày đăng và giờ đăng của kênh, nhắc trước 15 phút, link về trang Đăng.
8. Xem lại mọi màn ở 360 px. Sửa chỗ tràn ngang, nút nhỏ hơn 44 px, bàn phím che ô nhập.

**Không làm:** tự đăng lên TikTok, thông báo đẩy, app cài từ kho ứng dụng.

## Tự kiểm tra

1. Test giao diện: hai lần bấm đúng thứ tự; máy không có `canShare` thì hiện nút Tải về; `AbortError` không hiện lỗi.
2. Test: tệp `.ics` đúng giờ Việt Nam, chữ tiếng Việt và dấu phẩy được mã hóa đúng, dòng dài gập đúng chuẩn.
3. Test: yêu cầu có `X-Forwarded-Proto: https` nhận cookie `Secure`.
4. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Tắt Wi-Fi trên điện thoại, dùng 4G mở app. Thu lại một cảnh bằng micro điện thoại, xuất, rồi bấm Gửi sang TikTok và đăng ở chế độ chỉ mình tôi.
