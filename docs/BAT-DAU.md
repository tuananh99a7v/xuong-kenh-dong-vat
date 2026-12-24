# Bắt đầu

Thư mục này gồm mã nguồn hiện có và bộ tài liệu để nâng cấp nó. Prompt viết cho mọi trợ lý lập trình đọc được tệp trong dự án: Claude Code, Cursor, Codex, Copilot.

## Chuẩn bị

- Docker và Docker Compose
- .NET SDK 10, Node 24, git
- FFmpeg từ prompt 04, để chạy ngoài Docker: `sudo apt install ffmpeg`

## Cách dùng

1. Giải nén, mở terminal trong thư mục, chạy:

   ```bash
   git init && git add -A && git commit -m "00: điểm xuất phát"
   ```

2. Từ prompt 02 trở đi, chụp database trước mỗi prompt:

   ```bash
   mkdir -p sao-luu
   docker compose exec -T db pg_dump -U xuong_kenh -Fc xuong_kenh > sao-luu/truoc-prompt.dump
   ```

3. Mở trợ lý trong thư mục này và gửi:

   ```text
   Đọc AGENTS.md rồi làm theo prompts/01-chay-ban-hien-co.md. Chỉ làm prompt này.
   ```

4. Tự kiểm theo mục "Bạn kiểm tra" ở cuối tệp prompt.
5. Đạt thì mở phiên mới và gửi lại câu trên với tệp tiếp theo. Mỗi prompt một phiên để trợ lý không lẫn.

Trợ lý không đọc được tệp thì chép nguyên khối prompt vào, kèm `AGENTS.md` và các mục đặc tả mà prompt nhắc tới.

## Khi trợ lý làm sai

```text
Mục "Tự kiểm tra" số N chưa đạt: <chép lỗi vào đây>. Tìm nguyên nhân trước, nói cho tôi biết, rồi mới sửa. Không đổi test để cho qua.
```

Hỏng nặng thì quay về lần commit trước. Phải đưa cả database về theo, vì API tự chạy migration khi khởi động nên bảng có thể đã đổi. Các lệnh này bỏ hết những gì chưa commit và mọi dữ liệu nhập sau lúc chụp:

```bash
docker compose stop web api worker
git restore --staged --worktree . && git clean -fd
docker compose exec -T db dropdb -U xuong_kenh xuong_kenh
docker compose exec -T db createdb -U xuong_kenh xuong_kenh
docker compose exec -T db pg_restore -U xuong_kenh -d xuong_kenh < sao-luu/truoc-prompt.dump
docker compose up -d --build
```

Trước prompt 03 chưa có `worker` thì bỏ chữ đó ở dòng đầu. Thư mục `du-lieu/`, `sao-luu/` và tệp `.env` nằm trong `.gitignore` nên còn nguyên.

## Mục lục

| Tệp | Nội dung |
| --- | --- |
| `docs/KE-HOACH.md` | 6 giai đoạn, 23 prompt |
| `docs/01-muc-tieu-va-tinh-nang.md` | Làm gì, không làm gì, tiêu chí đạt |
| `docs/02-kien-truc.md` | Các khối, giữ gì và đổi gì |
| `docs/03-database.md` | Bảng, kèm SQL trong `docs/schema/` |
| `docs/04-api.md` | Đường dẫn và kiểu dữ liệu |
| `docs/05-man-hinh.md` | Màn hình điện thoại và máy tính |
| `docs/06-viec-nen-va-dung-video.md` | Hàng đợi, FFmpeg, phụ đề |
| `docs/07-dich-vu-ngoai.md` | TikTok, YouTube, kho cảnh, giọng máy, Claude |
| `docs/08-bao-mat.md` | Đăng nhập, khóa, dữ liệu |
| `docs/09-kiem-thu-va-trien-khai.md` | Test, Docker, sao lưu |
| `docs/NHAT-KY.md` | Đã làm tới đâu |
