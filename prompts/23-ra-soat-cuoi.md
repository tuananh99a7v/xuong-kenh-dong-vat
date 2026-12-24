# Prompt 23. Rà soát cuối

**Mục tiêu:** tìm và sửa những gì các bước trước để sót. Mở phiên mới, không dùng lại phiên đã viết mã.

**Đọc trước:** `AGENTS.md`, toàn bộ `docs/`, `docs/NHAT-KY.md`.

## Việc cần làm

1. **So đặc tả với mã.** Đi từng tiêu chí ở `docs/01` mục 5, ghi vào `docs/RA-SOAT.md`: đạt, chưa đạt, chưa kiểm được, kèm tên test hoặc cách đã kiểm. Không ghi đạt nếu chỉ đọc mã.
2. **So API.** Liệt kê mọi endpoint đã đăng ký, so với `docs/04`. Thừa hay thiếu đều ghi.
3. **So database.** `pg_dump --schema-only` rồi so với `docs/schema/`.
4. **Bảo mật.** Đi từng mục `docs/08`. Tìm khóa trong toàn bộ lịch sử git và trong log. Chạy `dotnet list package --vulnerable --include-transitive` và `npm audit --omit=dev`.
5. **Hỏng hóc.** Thử thật từng cái và ghi kết quả: tắt `db` giữa lúc lưu; tắt `worker` giữa lúc dựng; ổ đầy (dùng ổ nhỏ gắn riêng); mất mạng giữa lúc tải lên YouTube giả; hai người cùng sửa một video.
6. **Màn hình.** Mỗi đường dẫn ở `docs/05` mục 1, cỡ 360, 768 và 1.440 px, sáng và tối. Đi hết bằng bàn phím.
7. **Dọn.** Bỏ mã không dùng, sửa `README.md` cho đúng bản mới.
8. Nêu danh sách lỗi theo mức nặng nhẹ trước khi sửa. Sửa lỗi nặng ngay, mỗi lỗi có test đi kèm. Lỗi nhẹ ghi lại.

**Không làm:** thêm tính năng. Viết lại phần đang chạy tốt.

## Kết quả

`docs/RA-SOAT.md` cho biết từng tính năng đang ở đâu, và `./kiem-tra.sh` đạt.

## Tự kiểm tra

1. Mỗi dòng "đạt" trong `docs/RA-SOAT.md` có tên test hoặc cách đã kiểm.
2. Mỗi lỗi nặng đã sửa có một test từng hỏng trước khi sửa.
3. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Làm trọn một video mới từ ý tưởng tới lúc YouTube tự công khai, chỉ bằng app này. Chỗ nào phải rời app thì ghi lại, đó là việc cho đợt sau.
