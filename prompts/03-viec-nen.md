# Prompt 03. Việc nền có tiến độ

**Mục tiêu:** app chạy được việc dài ở một tiến trình riêng, có tiến độ, hủy được, và chạy tiếp sau khi máy tắt.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/02` mục 2, `docs/06` mục 1 đến 3, `docs/04` mục 2 (dòng 03), `docs/schema/03-viec-nen.sql`, `docs/ma-mau/HangDoi.sql`.

## Việc cần làm

1. Bảng `jobs`, `recurring_jobs` và migration.
2. `Jobs/JobQueue.cs`: `EnqueueAsync(type, payload, videoId, dedupeKey, runAt, priority)`. Trùng `dedupeKey` thì trả về việc đang có. Chạy trong giao dịch hiện có của `AppDbContext`. Dùng nguyên 9 câu lệnh trong `HangDoi.sql` qua Npgsql.
3. `Jobs/IJobHandler.cs`, `JobContext`, `JobRetryException` theo `docs/06` mục 1, gồm cả `OnEndedAsync` cho ba đường kết thúc: lỗi, hủy, worker chết.
4. `Jobs/JobWorker.cs`: hai làn, nhịp tim 20 giây, hủy, thử lại, trả việc khi tắt. `Jobs/RecurringScheduler.cs` cho việc hằng ngày.
5. `APP_ROLE` theo `docs/02` mục 2. Vai trò `worker` chờ tới khi không còn migration nào chưa chạy rồi mới lấy việc.
6. Bộ xử lý `Echo` (đếm tới n giây, báo tiến độ) chỉ đăng ký khi `Development`, và `Cleanup` lúc 03:30 giờ Việt Nam. `Cleanup` bây giờ xóa việc đã xong quá 30 ngày và nhận luôn phần dọn 30 ngày đang nằm trong `DbInitializer`.
7. Các đường dẫn `/api/jobs` và SSE.
8. `docker-compose.yml` thêm `worker`. `nginx.conf` thêm khối cho `/api/jobs/events` theo `docs/09` mục 3.
9. Giao diện: `core/jobs.ts` mở một `EventSource` dùng chung, tự nối lại, nối lại xong thì gọi `GET /api/jobs?active=true`. Chấm báo việc đang chạy ở thanh trên, trang `/viec` có tiến độ, Hủy, Chạy lại.

**Không làm:** thêm thư viện hàng đợi, thêm việc nào khác.

## Tự kiểm tra

1. Test: 4 worker cùng lấy 200 việc, mỗi việc chạy đúng một lần.
2. Test: việc đang chạy có `locked_until` đã qua được lấy lại; hết lượt thì thành `Failed`.
3. Test: hủy việc `Echo` 60 giây, sau 25 giây việc ở trạng thái `Canceled`. Chạy lại việc đã hủy thì nó chạy tới hết, không bị hủy ngay. `OnEndedAsync` được gọi ở cả ba đường kết thúc.
4. Test: `JobRetryException` xếp lại với giờ chạy lùi dần; lỗi thường thì dừng luôn.
5. Test giờ: `recurring_jobs` tính đúng 03:30 `Asia/Ho_Chi_Minh` cả trong container. `docker compose exec worker` phải đọc được múi giờ này.
6. Trong Docker, với tệp tạm `docker-compose.override.yml` đặt `ASPNETCORE_ENVIRONMENT=Development` cho `api` và `worker` (xóa sau khi thử): xếp việc `Echo` 60 giây, chạy `docker compose kill worker` rồi bật lại. Trong 3 phút việc phải chạy lại.
7. `curl -N localhost:8080/api/jobs/events` nhận sự kiện ngay, không dồn cục.

## Bạn kiểm tra

Khi chạy bằng `dotnet run`, gửi `curl -X POST localhost:5080/api/dev/echo -H 'Content-Type: application/json' -d '{"seconds":30}'`. Mở `/viec` xem thanh tiến độ tự chạy, bấm Hủy.
