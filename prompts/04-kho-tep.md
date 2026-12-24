# Prompt 04. Kho tệp

**Mục tiêu:** đưa phim, ảnh, nhạc và giọng vào app an toàn, xem lại được ngay trên trình duyệt.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/06` mục 4 và 8, `docs/08` mục 5, `docs/09` mục 3, `docs/04` dòng 04, `docs/05` mục 5, `docs/schema/04-kho-tep.sql`.

## Việc cần làm

1. Bảng `media_assets`, migration.
2. `Services/Media/IMediaStore` và bản lưu trên đĩa. Gốc kho lấy từ cấu hình `MediaRoot`, mặc định `du-lieu/kho` ở gốc dự án khi `dotnet run`, `/du-lieu/kho` trong Docker. Mọi đường dẫn ghép ra phải nằm trong gốc, sai thì ném lỗi.
3. `Services/Media/Ffmpeg.cs`: chạy `ffmpeg`, `ffprobe` bằng `ArgumentList`, đọc tiến độ, hủy thì giết cả cây tiến trình. Thiếu FFmpeg thì báo "Máy chưa có FFmpeg" thay vì lỗi lạ.
4. `POST /api/media`: ghi luồng thẳng xuống đĩa, không đọc cả tệp vào bộ nhớ. Nâng giới hạn Kestrel và form lên 520 MB chỉ cho đường dẫn tải lên.
5. Việc `ProcessMedia`. Ruột tệp không khớp loại hoặc không đọc được thì `Failed` kèm câu dễ hiểu và xóa tệp. `OnEndedAsync` đổi tệp sang `Failed` để không kẹt ở `Processing`. Phần kiểm tra tệp đang được dùng viết thành một chỗ, để prompt 05, 06 và 07 thêm bảng của mình vào.
6. `GET /api/media/{id}/content` có Range, `nosniff`, ETag theo mã tệp và `variant`.
7. `Dockerfile` của API cài `ffmpeg` bằng `apt-get`, vẫn không chạy bằng `root`.
8. Compose: gắn `./du-lieu:/du-lieu` cho `api`, `worker`. Thêm dịch vụ `khoi-tao` dùng image API, chạy một lần bằng `user: root` để tạo thư mục và giao cho `HOST_UID:HOST_GID`; `api`, `worker` chạy bằng đúng người dùng đó và chờ nó xong (`service_completed_successfully`). Lý do ở `docs/09` mục 3.
9. `nginx.conf`: `client_max_body_size 520m`, `proxy_request_buffering off`.
10. `Cleanup` thêm phần thư mục tạm và tệp xóa mềm quá 30 ngày.
11. Giao diện: trang `/kho-canh`, thẻ Của tôi. Tải lên bằng nút và kéo thả, có tiến độ tải, xem nhanh, sửa tác giả và giấy phép, xóa có Hoàn tác.

**Không làm:** tìm cảnh trên mạng (08), gắn clip vào cảnh (06).

## Tự kiểm tra

1. Test tạo tệp thật bằng `ffmpeg -f lavfi -i testsrc2`: tải lên MP4, đọc đúng kích thước và độ dài, có bản xem nhanh và ảnh nhỏ.
2. Test: tệp HTML đổi tên thành `a.mp4`, tệp danh sách phát HLS đổi tên thành `b.mp4` đều bị từ chối.
3. Test: yêu cầu `Range: bytes=0-99` trả 206 và đúng 100 byte.
4. Test: tên tệp `../../x.mp4` không tạo gì ngoài kho.
5. Trong Docker chạy một lần rồi `dotnet run` tải tệp lên vẫn ghi được, và ngược lại.
6. Trong Docker: tải một tệp trên 100 MB qua cổng 8080. Bộ nhớ của `api` không tăng theo cỡ tệp (`docker stats`).
7. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Kéo một video quay bằng điện thoại vào Kho cảnh. Vài giây sau xem được, tua được.
