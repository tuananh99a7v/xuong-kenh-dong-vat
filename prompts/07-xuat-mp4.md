# Prompt 07. Xuất MP4

**Mục tiêu:** bấm một nút, có tệp MP4 dọc đăng được. Hết prompt này là xong giai đoạn 1.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/06` mục 7 và 8, `docs/04` dòng 07 và mục 3, `docs/schema/07-ban-xuat.sql`, `docs/ma-mau/DungVideo.cs`.

## Việc cần làm

1. Bảng `renders`, migration.
2. Chép `docs/ma-mau/phong/` vào `backend/XuongKenh.Api/fonts/`, kèm `OFL.txt`, và cho đi theo khi publish. Không dùng tệp `.woff` của giao diện vì phông ở đó bị tách từng phần.
3. `RenderInputs`: bản chụp mọi thứ ảnh hưởng tới kết quả, đưa vào `payload` của việc, và tính `input_hash` từ đó. Bộ xử lý chỉ đọc bản chụp, không đọc lại video. Cùng băm, cùng loại, tệp còn thì trả bản cũ.
4. Bộ xử lý `RenderVideo` theo 6 bước ở `docs/06` mục 7, dùng `FfmpegArgs.Segment` và `Final`. Bản nháp vẫn dùng chung các đoạn đã dựng.
5. Kiểm tra kết quả bằng `ffprobe -count_frames` trước khi giao.
6. `POST /api/videos/{id}/renders`: 422 kèm danh sách vấn đề khi chưa đủ; 507 khi ổ còn dưới 1 GB. `dedupeKey` là mã video, loại và `input_hash`, để sửa xong xuất lại không bị trả về việc cũ. Ghi `scenes` gồm mã cảnh và số khung vào `renders`.
7. `isOutdated` là khi băm hiện tại khác băm của bản đó.
8. `GET /api/videos/{id}/package.zip`: `01-canh/` (clip gốc đánh số), `02-giong/`, `phu-de.srt`, `kich-ban.txt`, `nguon-canh.txt`. Ghi thẳng ra luồng, không tạo zip trong bộ nhớ.
9. Giao diện: hai nút xuất, tiến độ "Đang dựng cảnh 3 trên 7", xem và tải tệp ngay tại màn Dựng, danh sách các bản đã xuất.
10. `Cleanup` thêm: đoạn dựng quá 14 ngày không dùng, bản nháp quá 14 ngày. `DELETE /api/media/{id}` trả 409 với bản xuất đang gắn với một lần đăng (từ prompt 14).

**Không làm:** hiệu ứng chuyển cảnh, chữ chạy từng từ, nhiều lớp hình.

## Tự kiểm tra

1. Test dựng thật với 3 cảnh tạo bằng FFmpeg: một clip ngang cắt đầy, một clip ngang nền mờ, một ảnh; một cảnh không lời. Kiểm tra 1080x1920, số khung đúng bằng tổng, có tiếng 48 kHz.
2. Test: chữ trên màn hình chứa `{\fs200}` và `\N` không làm vỡ định dạng.
3. Test: sửa một cảnh rồi xuất lại, chỉ một đoạn được dựng lại. Chỉ kéo phần giữ lại của clip ngang cũng phải dựng lại đoạn đó. Sửa kịch bản lúc đang dựng thì bản ra vẫn theo lúc bấm và bị đánh dấu là cũ.
4. Test: hủy giữa chừng, không còn tiến trình `ffmpeg` nào và thư mục tạm đã xóa.
5. Trong Docker: xuất được, chữ tiếng Việt có dấu hiện đúng phông (chụp một khung hình ra xem).
6. `ffmpeg -i ra.mp4 -af ebur128 -f null -` cho độ lớn trong khoảng -15 đến -13 LUFS.
7. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Xuất bản cuối của video bạch tuộc, chép sang điện thoại, xem cả tiếng lẫn chữ. Đăng thử được ở chế độ riêng tư là giai đoạn 1 xong.
