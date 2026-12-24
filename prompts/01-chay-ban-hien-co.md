# Prompt 01. Chạy bản hiện có, dựng lưới an toàn

**Mục tiêu:** app hiện có chạy được bằng Docker trên máy này, và có một lệnh kiểm tra mọi thứ trước khi thêm tính năng.

**Đọc trước:** `AGENTS.md`, `README.md`, `docs/NHAT-KY.md`, `docs/09` mục 1 và 2.

## Việc cần làm

1. Chạy `docker compose up -d --build`, xem log cả ba dịch vụ. Bản này chưa từng được chạy bằng Docker thật, nên lỗi ở bước này là bình thường: tìm nguyên nhân và sửa ít nhất có thể.
2. Chạy `node --test tests/api.test.mjs`. Test tạo dữ liệu thử rồi tự xóa.
3. Tạo `backend/XuongKenh.Tests` (xUnit, net10.0), thêm vào `XuongKenh.slnx`:
   - `ApiFactory` dùng `WebApplicationFactory<Program>`, tự tạo database `xuong_kenh_test` trên cổng 5433, xóa khi xong. Thêm `public partial class Program;` nếu cần.
   - Test: `/api/health` trả `ok`; có 62 ý tưởng gốc và 10 kịch bản; sửa video bằng `version` cũ trả 409.
4. Tạo `kiem-tra.sh` theo `docs/09` mục 2, cho phép chạy (`chmod +x`).
5. Kiểm tra `.gitignore` có `.env`, `du-lieu/`, `sao-luu/`. Thêm nếu thiếu.

**Không làm:** thêm tính năng, đổi giao diện, nâng phiên bản gói.

## Kết quả

- `http://localhost:8080` mở ra Kế hoạch và 62 ý tưởng.
- `./kiem-tra.sh` in "Đạt hết".

## Tự kiểm tra

1. `docker compose ps` cho thấy cả ba dịch vụ đang chạy, `db` ở trạng thái healthy.
2. `curl -s localhost:8080/api/health` trả `{"status":"ok"}`.
3. Chạy `./kiem-tra.sh` hai lần liền đều đạt, và database `xuong_kenh` không có dữ liệu thử còn sót.

## Bạn kiểm tra

Mở app, tạo một video từ ý bất kỳ, sửa một chữ, tải lại trang. Chữ vừa sửa phải còn.
