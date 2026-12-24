# Prompt 08. Tìm cảnh miễn phí

**Mục tiêu:** tìm cảnh từ ba kho trong một ô, bấm lấy về là có tệp kèm đủ giấy phép.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/07` mục 3, `docs/05` mục 5, `docs/04` dòng 08 và mục 3, `docs/schema/08-tim-canh.sql`. Mở lại trang tài liệu của Pexels, Pixabay và API của Wikimedia Commons trước khi viết.

## Việc cần làm

1. Thêm Refit. `Services/Footage/IFootageProvider` với `Search` và `Resolve(externalId)`. Ba bản: Pexels, Pixabay, Commons. Địa chỉ gốc nằm trong cấu hình để test trỏ sang máy chủ giả.
2. Khóa đọc từ `PEXELS_API_KEY`, `PIXABAY_API_KEY`. Không có khóa thì kho đó ở trạng thái chưa dùng được, hai kho kia vẫn chạy.
3. Nhớ kết quả tìm 24 giờ trong `footage_searches`. Hết lượt (429) thì trả kết quả cũ nếu còn, không thì báo kho nào hết lượt và khi nào thử lại, theo `X-Ratelimit-Reset` nếu có.
4. Commons: gửi `User-Agent` có tên app, không gửi thông tin cá nhân. Lấy tác giả và giấy phép từ `extmetadata`, bỏ thẻ HTML. Chỉ giữ CC0, phạm vi công cộng, CC BY, CC BY-SA; giấy phép không đọc được thì loại.
5. `POST /api/footage/import`: máy chủ tự hỏi lại kho bằng `externalId`, không nhận địa chỉ tệp từ trình duyệt. Chọn bản có cạnh ngắn từ 1080 trở lên, không có thì bản lớn nhất. Đã lấy rồi thì trả tệp cũ.
6. Việc `ImportFootage` tải về rồi đi tiếp như tệp thường. Chụp lại tác giả, giấy phép, link gốc vào `media_assets`.
7. Giao diện: thẻ Tìm trên mạng. Hiện tên kho và tác giả ở từng kết quả, có link về trang gốc. Từ khóa điền sẵn từ `keyword` của cảnh khi đi từ màn Dựng.
8. Chuyển phần luật nền tảng của trang "Cảnh, luật" sang trang `/thiet-lap` mới, bỏ mục cũ khỏi thanh chính, đường dẫn `/canh-quay` chuyển hướng sang `/kho-canh`.
9. Mô tả đăng tự có phần ghi công: CC BY và CC BY-SA bắt buộc, kèm "đã cắt và chỉnh"; Pexels và Pixabay ghi khi có tên tác giả.

**Không làm:** lấy cảnh từ YouTube, TikTok hay trang khác. Tự tin rằng kết quả đúng loài.

## Tự kiểm tra

1. Test với máy chủ giả cho cả ba kho, gồm trường hợp thiếu trường, 429 và 500.
2. Test: tìm hai lần cùng từ khóa chỉ gọi kho một lần.
3. Test: tệp Commons có giấy phép lạ không xuất hiện.
4. Test: `import` với `externalId` lạ trả 404, không tải gì.
5. Test: khóa không xuất hiện trong log hay phản hồi.
6. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Điền hai khóa vào `.env`, tìm `octopus swimming`, lấy một cảnh từ mỗi kho. Mở sổ nguồn cảnh, tác giả và giấy phép phải có sẵn.
