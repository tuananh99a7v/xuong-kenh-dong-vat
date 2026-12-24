# Prompt 21. Loạt video và nhiều kênh

**Mục tiêu:** làm loạt có tập, và chạy thêm kênh thứ hai trong cùng app.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/04` dòng 21 và mục 4, `docs/05` mục 1, `docs/schema/21-loat-video.sql`.

## Việc cần làm

1. Bảng `series`, cột `series_id`, `episode_no`, migration.
2. Tạo video trong loạt: lấy số từ `series.next_episode` và tăng nó trong cùng một câu `UPDATE ... RETURNING`. Không tính từ số lớn nhất, vì video đã xóa bị ẩn khỏi truy vấn. Câu mở vào đầu lời cảnh 1, câu kết vào cuối lời cảnh cuối. Sửa loạt không đổi video đã có.
3. Kiểu nội dung và tên loạt đi vào câu lệnh Claude khi viết kịch bản cho video trong loạt.
4. Xếp lịch trộn đều: không xếp hai tập cùng loạt vào hai ngày đăng liền nhau nếu còn video khác.
5. Kênh: tạo, sửa, lưu trữ. Không lưu trữ kênh cuối cùng. Kênh còn lịch đăng YouTube chưa tới giờ thì từ chối và nói rõ.
6. Giao diện: nút đổi kênh ở góc trên, nhớ kênh theo máy. Đổi kênh thì tải lại kế hoạch, kết quả, tài khoản, loạt. Lưu xong bản đang gõ rồi mới đổi.
7. Kế hoạch lọc được theo loạt, thẻ video hiện "Hiểu lầm thường gặp, tập 3".

**Không làm:** quyền riêng theo từng kênh. Bộ nhóm riêng cho kênh không nói về động vật.

## Tự kiểm tra

1. Test: 10 lần tạo tập cùng lúc ra 10 số khác nhau, liền nhau.
2. Test: dữ liệu của kênh A không xuất hiện ở bất kỳ đường dẫn nào khi hỏi kênh B: video, lịch, số liệu, báo cáo, tài khoản.
3. Test: xóa tập 2 rồi tạo mới ra tập kế tiếp, không dùng lại số 2.
4. Test: sửa tiêu đề video không làm mất loạt và số tập.
5. Test giao diện: đổi kênh lúc đang gõ không mất chữ.
6. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Tạo loạt "Hiểu lầm về động vật", thêm hai tập, xếp lịch. Tạo kênh thứ hai, đổi qua lại, kế hoạch của hai kênh không lẫn.
