# 02. Kiến trúc

## 1. Các khối

```mermaid
flowchart LR
  subgraph May["Máy của bạn (Docker Compose)"]
    web["web: nginx + Angular"]
    api["api: .NET 10"]
    worker["worker: cùng mã với api, có FFmpeg"]
    db[("PostgreSQL 18")]
    kho[("du-lieu/kho: tệp")]
    backup["backup: pg_dump mỗi đêm"]
  end
  dt["Điện thoại, qua Tailscale HTTPS"] --> web
  pc["Trình duyệt trên máy"] --> web
  web -->|/api| api
  api --> db
  api --> kho
  api -.->|ghi việc vào bảng jobs| db
  worker -->|lấy việc| db
  worker --> kho
  backup --> db
  worker --> ngoai["YouTube, TikTok, Pexels, Pixabay, Commons, Azure"]
  api --> claude["Claude API (tùy chọn)"]
```

## 2. Một project, hai vai trò

`api` và `worker` chạy cùng một image. Biến `APP_ROLE` quyết định:

| APP_ROLE | Nhận HTTP | Chạy việc nền | Chạy migration |
| --- | --- | --- | --- |
| `api` | có | không | có |
| `worker` | chỉ `/api/health` | có | không, chờ tới khi bảng đã đúng bản |
| `all` (mặc định khi `dotnet run`) | có | có | có |

Cách này giữ mã ở một chỗ, mà dựng video nặng vẫn không làm API đứng.

## 3. Thư mục backend

```text
backend/
  XuongKenh.slnx
  XuongKenh.Api/
    Domain/        thực thể, enum, kiểu nhỏ trong jsonb
    Data/          DbContext, migration, nạp mẫu
    Endpoints/     mỗi nhóm đường dẫn một tệp
    Jobs/          JobQueue, JobWorker, IJobHandler, từng loại việc
    Services/
      Ai/          Claude, câu lệnh, đọc câu trả lời, sổ chi phí
      Media/       kho tệp, FFmpeg, ffprobe
      Render/      phụ đề, tham số FFmpeg, dựng
      Footage/     Pexels, Pixabay, Commons
      Voice/       giọng máy
      Platforms/   OAuth, YouTube, TikTok
      Security/    BaoVe.cs, mật khẩu
    Seed/
    fonts/         BeVietnamPro-Bold.ttf, OFL.txt
  XuongKenh.Tests/ xUnit, chạy với PostgreSQL thật trong Docker Compose
```

## 4. Thư mục giao diện

```text
frontend/src/app/
  core/     api, store, models, jobs (nghe SSE), auth
  shared/   thẻ, hộp thoại, máy nhắc chữ, thu giọng, chọn tệp, thanh tiến độ
  pages/    kế hoạch, ý tưởng, kho cảnh, kết quả, thiết lập, đăng nhập, đăng từ điện thoại
  pages/video/   kịch bản, dựng, đăng, số liệu
```

## 5. Giữ gì, đổi gì so với mã hiện có

| Phần | Giữ nguyên | Đổi |
| --- | --- | --- |
| Kho 62 ý tưởng, 10 kịch bản | Nội dung và cách nạp | Cảnh có thêm mã `Id`; ý tưởng gắn loài (16) |
| Soạn video, tự lưu, chống ghi đè bằng `xmin` | Toàn bộ | Thêm các trang con Dựng, Đăng, Số liệu |
| Máy nhắc chữ | Có | Thêm chế độ thu giọng (05) |
| Sổ nguồn cảnh `credits` | Vẫn nhập tay được | Tự thêm từ clip đang dùng (08) |
| Lịch đăng | Có | Theo từng kênh (02), nối với hẹn giờ YouTube (14) |
| Số liệu ghi tay `video_posts` | Bảng và các ô | Thành số mới nhất, lịch sử nằm ở `metric_snapshots` (19) |
| Nhờ Claude, chép dán khi không có khóa | Toàn bộ | Thêm sổ chi phí (17), việc kiểm chứng (18) |
| `/api/settings`, bảng `channel_settings` | Không | Thay bằng kênh (02) |
| `db`, `api`, `web` trong Compose | Có | Thêm `worker` (03), `backup` (12), thư mục `du-lieu/` (04) |

## 6. Vì sao không dùng

- **Kafka, RabbitMQ:** một máy, vài chục việc mỗi ngày. Bảng `jobs` với `FOR UPDATE SKIP LOCKED` đủ dùng, xem được bằng SQL và nằm chung bản sao lưu.
- **Tách microservice:** thêm mạng và triển khai mà không giải quyết việc gì ở quy mô này.
- **Hangfire:** tốt, nhưng app cần tiến độ và nút hủy ngay trong giao diện của mình. Viết hàng đợi hết khoảng 200 dòng, câu lệnh đã có sẵn ở `docs/ma-mau/HangDoi.sql`.
- **MinIO, S3:** thư mục trên đĩa đơn giản hơn. Mã đi qua `IMediaStore` nên sau này đổi được.
- **Thư viện SDK của Google, TikTok:** chỉ dùng vài đường dẫn. Refit gọn hơn và app tự giữ token mã hóa.

## 7. Thời gian

- Database lưu UTC (`timestamptz`). Giờ đăng, giờ chạy mỗi đêm tính theo `Asia/Ho_Chi_Minh`.
- Project đang bật `InvariantGlobalization`. Điều này không ảnh hưởng `TimeZoneInfo`, miễn là image có dữ liệu múi giờ (`tzdata`). Prompt 03 kiểm tra bằng test.
