# Prompt 17. Sổ chi phí AI

**Mục tiêu:** biết mỗi lần nhờ Claude tốn bao nhiêu và không bao giờ vượt hạn mức bạn đặt.

**Đọc trước:** `AGENTS.md`, `docs/NHAT-KY.md`, `docs/07` mục 6, `docs/04` dòng 17, `docs/schema/17-so-ai.sql`, `Services/Ai/ClaudeClient.cs`. Mở lại trang giá của Claude API.

## Việc cần làm

1. Bảng `ai_runs`, migration. Hạn mức nằm ở `app_settings`, mặc định 5 USD mỗi tháng.
2. `IClaudeClient.AskAsync` trả về `ClaudeReply(Text, Usage)` thay cho `string`. `Usage` cộng dồn qua các lượt tạm dừng: token vào, token ghi nhớ đệm, token đọc nhớ đệm, token ra, số lần tìm web.
3. Giữ nguyên phần xử lý từ chối, tạm dừng, hết giờ và chuyển mô hình dự phòng đang có.
4. Giá nằm trong `appsettings.json`, theo tên mô hình. Mô hình không có giá thì ghi token, tiền để 0 và hiện "chưa rõ giá", không đoán.
5. Giữ chỗ trước khi gọi: trong một giao dịch có `pg_advisory_xact_lock`, cộng tiền tháng này (gồm cả dòng `Running`) với ước tính của lần này; vừa hạn mức thì thêm dòng `Running` mang tiền ước tính. Gọi xong thì thay bằng tiền thật. Ước tính gồm token vào theo độ dài câu lệnh, token ra trung bình 10 lần gần nhất cùng loại việc, và số lần tìm web tối đa. Dòng `Running` quá 15 phút coi là lỗi nhưng vẫn giữ tiền ước tính. Hạn mức 0 luôn chặn, kể cả với mô hình chưa rõ giá. Bị chặn thì không gọi. Giao diện tự chuyển sang hộp chép dán với câu "Đã gần hết hạn mức tháng này, bạn dán giúp nhé".
6. Lần gọi lỗi mà API có trả về số token thì vẫn ghi. Lần chép dán ghi một dòng `thu-cong` với tiền 0.
7. Tháng tính theo giờ Việt Nam.
8. Thiết lập: mục Claude hiện tiền tháng này, thanh hạn mức, 20 lần gần nhất, ô sửa hạn mức (chỉ chủ).

**Không làm:** đổi mô hình mặc định. Gọi API thật trong test.

## Tự kiểm tra

1. Test cách tính: 10.000 token vào và 2.000 token ra ở giá 4 và 20 USD cho 1 triệu token là 0,08 USD; thêm 3 lần tìm web ở giá 10 USD cho 1.000 lượt là 0,11 USD.
2. Test: hai lần gọi cùng lúc khi còn ít hạn mức không cùng lọt qua.
3. Test: lượt tạm dừng rồi chạy tiếp được cộng đủ token.
4. Test: không có khóa thì mọi thứ chạy như trước.
5. `./kiem-tra.sh` đạt.

## Bạn kiểm tra

Đặt hạn mức 0, bấm nhờ Claude viết kịch bản. App phải mở hộp chép dán, không gọi API.
