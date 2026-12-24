# Prompt 12. Sao lưu và chạy lâu dài

**Mục tiêu:** máy khởi động lại app tự chạy, mỗi đêm có bản sao lưu đã biết chắc là khôi phục được.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/09` mục 3, 5 và 6, `docs/04` dòng 12.

## Việc cần làm

1. Dịch vụ `backup` trong Compose bằng image `postgres:18-alpine` và một script `sh`: chờ tới 02:30 giờ Việt Nam, `pg_dump -Fc` ra tệp tạm, kiểm tra bằng `pg_restore -f /dev/null` (đọc hết tệp; `--list` chỉ đọc phần đầu nên không thấy tệp bị cụt), đổi tên, giữ 14 bản mới nhất. Chạy ngay một lần nếu bản mới nhất cũ hơn 24 giờ.
2. `khoi-phuc.sh <tệp>`: dừng `api`, `worker`; khôi phục vào database tên mới; đếm vài bảng chính; chuyển việc `Queued`, `Running` thành `Canceled` để không chạy lại việc đã làm sau lúc sao lưu; đổi tên database cũ thành `xuong_kenh_cu_<ngày>`; đổi tên bản mới; bật lại. Hỏi xác nhận trước khi đổi tên. Không xóa database cũ.
3. `GET /api/system/status`: chỗ trống của kho, dung lượng từng loại tệp, giờ và cỡ bản sao lưu cuối (đọc `./sao-luu` gắn chỉ đọc), số việc chờ quá 2 phút.
4. Thiết lập có mục Hệ thống. Thanh trên hiện cảnh báo khi ổ còn dưới 5 GB, bản sao lưu cũ hơn 48 giờ, hoặc việc chờ quá 2 phút (nghĩa là worker không chạy).
5. `restart: unless-stopped` cho mọi dịch vụ chạy lâu, `stop_grace_period: 40s` cho `worker`, giới hạn log `max-size: 10m`, `max-file: 3`.
6. Thêm mục "Nâng cấp" vào `README.md`: sao lưu, `git pull`, `docker compose up -d --build`, cách quay lại.

**Không làm:** đẩy bản sao lưu lên dịch vụ đám mây.

## Tự kiểm tra

1. Chạy thử thật trên bản sao: sao lưu, sửa một video, khôi phục, video về như cũ. Ghi lệnh đã chạy và kết quả vào nhật ký.
2. Cắt một tệp sao lưu còn một nửa bằng `head -c` rồi chạy `khoi-phuc.sh`: script dừng, database đang dùng không đổi.
3. Tạo 16 tệp giả, script giữ đúng 14 bản mới nhất.
4. Tắt `worker`, xếp một việc, sau 2 phút giao diện có cảnh báo.
5. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Khởi động lại máy tính, mở app không cần gõ lệnh nào. Hết prompt này là xong giai đoạn 3.
