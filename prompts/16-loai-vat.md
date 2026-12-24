# Prompt 16. Danh mục loài

**Mục tiêu:** mỗi video biết mình nói về loài nào, và nhắc bạn khi chọn clip dễ nhầm loài.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/07` mục 5, `docs/05` mục 4, `docs/04` dòng 16 và mục 4, `docs/schema/16-loai-vat.sql`.

## Việc cần làm

1. Gọi thử trước khi viết mã: `curl 'https://api.gbif.org/v2/species/match?scientificName=Pseudoryx%20nghetinhensis'` và một tên sai chính tả. Lưu hai câu trả lời thật vào `backend/XuongKenh.Tests/Mau/` làm dữ liệu test. Dựa vào đó mà viết kiểu dữ liệu, không đoán.
2. Bảng `species`, cột `species_id`, chuyển dữ liệu từ 62 ý tưởng như tệp SQL. `DbInitializer` cũng tạo và gắn loài sau khi nạp ý mẫu, vì trên database mới, migration chạy trước khi có ý nào.
3. `POST /api/species/{id}/match`: hỏi GBIF, lưu mã, tên được chấp nhận, kiểu khớp. Khớp gần đúng hoặc không khớp thì giao diện hiện cảnh báo, không tự sửa tên của bạn.
4. Sửa được tên Việt, tên Anh, tên khoa học, danh sách loài dễ nhầm và cách phân biệt.
5. Ý tưởng và video chọn được loài. Tạo video từ ý tưởng thì lấy theo loài của ý.
6. Màn Dựng: ở mỗi clip hiện "Cần: cu li nhỏ (Xanthonycticebus pygmaeus). Dễ nhầm: cu li lớn, mắt và mặt khác nhau thế nào", kèm nút "Đúng loài". Đổi clip thì dấu này về chưa xác nhận.
7. Mục kiểm tra `loai` tự đạt khi mọi clip đã xác nhận, không cho tích tay nữa. Video không có loài thì vẫn tích tay như cũ.
8. Kho cảnh: từ khóa gợi ý lấy thêm tên tiếng Anh của loài.

**Không làm:** nhận diện loài bằng AI. Tự điền loài dễ nhầm bằng AI mà không đánh dấu.

## Tự kiểm tra

1. Test trên cả hai đường, database cũ được nâng lên và database mới tinh: đủ 62 loài từ kho gốc, mọi ý gốc đều có loài.
2. Test bằng hai mẫu thật: tên đúng và tên sai chính tả cho kết quả khác nhau.
3. Test: GBIF lỗi hoặc 429 thì app vẫn lưu loài, trạng thái là chưa đối chiếu.
4. Test: sửa tiêu đề video không làm mất loài đã chọn.
5. Test: thay clip thì `speciesOk` về `false` và mục `loai` về chưa đạt.
6. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Mở video "Cu li giơ tay không phải vì thích", thêm loài dễ nhầm là khỉ lùn tarsier, rồi chọn clip. Lời nhắc phải hiện ngay cạnh clip.
