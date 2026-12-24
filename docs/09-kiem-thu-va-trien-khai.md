# 09. Kiểm thử và triển khai

## 1. Các lớp test

| Lớp | Công cụ | Kiểm gì |
| --- | --- | --- |
| Đơn vị backend | xUnit | Phụ đề, thời lượng, tham số FFmpeg, câu trích, chặn mạng nội bộ |
| Tích hợp backend | xUnit, `WebApplicationFactory`, PostgreSQL trong Compose | Đường dẫn, quyền, hàng đợi, migration |
| Dịch vụ ngoài | Máy chủ giả ngay trong test | YouTube, TikTok, kho cảnh, giọng máy, GBIF |
| Dựng thật | FFmpeg với clip tạo bằng `testsrc2` | Số khung, kích thước, có tiếng |
| Giao diện | Vitest có sẵn | Store, tính toán, luồng thu giọng |
| Toàn app | `tests/api.test.mjs` có sẵn | Chạy với bản Docker |

Test tích hợp tự tạo database `xuong_kenh_test` trên cổng 5433 và xóa khi xong. Không bao giờ dùng database `xuong_kenh`. Test cần FFmpeg mà máy không có thì báo bỏ qua, không báo đạt.

## 2. `kiem-tra.sh`

Một lệnh chạy mọi thứ, tạo ở prompt 01:

```bash
#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
docker compose up -d --wait db
dotnet test backend/XuongKenh.slnx
(cd frontend && npm test -- --watch=false && npm run build)
docker compose build
echo "Đạt hết"
```

## 3. Docker Compose đích

| Dịch vụ | Từ | Ghi chú |
| --- | --- | --- |
| `db` | có sẵn | |
| `api` | có sẵn | `APP_ROLE=api`, gắn `./du-lieu:/du-lieu` |
| `worker` | 03 | cùng image, `APP_ROLE=worker`, `stop_grace_period: 40s` |
| `web` | có sẵn | nginx |
| `backup` | 12 | image `postgres:18-alpine`, ghi vào `./sao-luu` |

Sửa trong `frontend/nginx.conf`:

- `client_max_body_size 520m;` từ prompt 04. Mặc định của nginx là 1 MB nên không sửa thì tệp nào cũng bị từ chối.
- Trong `/api/`: `proxy_request_buffering off;` từ prompt 04.
- Khối riêng cho `/api/jobs/events`: `proxy_buffering off; proxy_read_timeout 1h;` từ prompt 03.
- `proxy_set_header Host $http_host;` từ prompt 10.

Kestrel cũng giới hạn thân yêu cầu ở khoảng 30 MB. Đường dẫn tải lên phải nâng giới hạn riêng.

Trên Linux, `du-lieu/` được dùng chung bởi container và `dotnet run`, nên hai bên phải cùng một người dùng. `api` và `worker` chạy với `user: "${HOST_UID:-1000}:${HOST_GID:-1000}"`, và một dịch vụ khởi tạo chạy một lần giao thư mục cho người dùng đó. Người dùng của bạn khác 1000 (xem bằng `id -u`) thì điền vào `.env`.

## 4. Chạy khi phát triển

```bash
docker compose up -d db
# dotnet run không tự đọc .env, nên nạp trước:
set -a; [ -f .env ] && . ./.env; set +a
(cd backend/XuongKenh.Api && dotnet run)      # APP_ROLE=all, cổng 5080
# mở terminal khác
cd frontend && npm start                      # cổng 4200
```

## 5. Sao lưu và khôi phục

- `backup` chạy lúc 02:30, `pg_dump -Fc` vào `sao-luu/`, giữ 14 bản. Tệp ghi xong và đọc thử được hết mới đổi tên, để bản dở không bị nhầm là bản tốt.
- Tệp trong `du-lieu/kho` không nằm trong bản này. Chép cả thư mục sang ổ khác khi cần.
- Khôi phục bằng `./khoi-phuc.sh sao-luu/<tệp>`: khôi phục vào database mới, kiểm tra được rồi mới đổi tên thay database cũ.

## 6. Máy và ổ đĩa

Trên máy thử 4 nhân, video mẫu 14,7 giây có 4 cảnh dựng bản cuối hết khoảng 17 giây. Máy của bạn sẽ khác. Clip gốc là phần tốn chỗ nhất.

App cảnh báo khi ổ còn dưới 5 GB và không nhận việc dựng khi còn dưới 1 GB.
