# Nhật ký xây dựng

Trợ lý ghi thêm vào cuối sau mỗi prompt. Mục mới nhất nằm dưới cùng.

## 00, 24/12/2026: điểm xuất phát

- Mã hiện có: 62 ý tưởng, 10 kịch bản, soạn video theo cảnh, máy nhắc chữ, sổ nguồn cảnh, lịch đăng, số liệu ghi tay, nhờ Claude.
- Chưa từng chạy `docker compose up` thật. Prompt 01 kiểm tra việc này trước tiên.
- Đã chạy thử trước khi giao tài liệu:
  - SQL trong `docs/schema/` chạy nối tiếp trên PostgreSQL 16 với 62 ý tưởng và 10 kịch bản thật, dữ liệu cũ giữ nguyên.
  - Câu lệnh hàng đợi với 8 tiến trình cùng lấy 400 việc, không trùng.
  - `docs/ma-mau/*.cs` trên .NET 10.0.16; dựng ra MP4 1080x1920 đúng số khung, có tiếng và phụ đề, bằng FFmpeg 6.1.1.
  - `PhuDe.cs` với lời của mọi kịch bản và ý tưởng: không dòng nào quá 34 ký tự, không mất chữ.
- Chưa chạy: cả 23 prompt (máy soạn tài liệu không tải được gói NuGet và image Docker), PostgreSQL 18, dịch vụ ngoài thật, điện thoại thật.

## 01, 24/12/2026: chạy bản hiện có, dựng lưới an toàn

- Tệp chính: `backend/Dockerfile`, `backend/XuongKenh.Api/Program.cs`, `backend/XuongKenh.Tests/` (mới), `backend/XuongKenh.slnx`, `kiem-tra.sh` (mới).
- `docker compose up -d --build` chạy được. Lỗi gặp phải và đã sửa: ảnh `aspnet:10.0` thiếu `libgssapi_krb5.so.2` nên Npgsql in dòng `Error:` khi dò hỗ trợ GSSAPI lúc khởi động (không chặn chạy nhưng in log xấu); đã thêm bước cài `libgssapi-krb5-2` vào `backend/Dockerfile`. Dòng `fail` về `__EFMigrationsHistory` đúng như README mô tả, không phải lỗi.
- `node --test tests/api.test.mjs`: 8/8 đạt với bản Docker đang chạy.
- Đã tạo `backend/XuongKenh.Tests` (xUnit, net10.0), thêm vào `XuongKenh.slnx`. `ApiFactory` dùng `WebApplicationFactory<Program>`, tự tạo/xóa database `xuong_kenh_test` trên cổng 5433 bằng kết nối Npgsql thẳng tới database `xuong_kenh` (cùng người dùng với Compose). Thêm `public partial class Program;` vào cuối `Program.cs` để test project truy cập được. 3 test: `/api/health` trả `ok`; đủ 62 ý tưởng gốc và 10 kịch bản; sửa video bằng `version` cũ trả 409. Chạy `dotnet test` hai lần liên tiếp đều đạt, database `xuong_kenh_test` không còn sót lại.
- Đã tạo `kiem-tra.sh` đúng theo mẫu `docs/09` mục 2.
- `.gitignore` đã có sẵn `.env`, `du-lieu/`, `sao-luu/` từ trước, không cần thêm.
- Việc còn nợ:
  - Thư mục dự án đang nằm trên ổ gắn kiểu `fuseblk` (NTFS qua FUSE) của máy soạn tài liệu, ổ này không giữ được bit thực thi của file (đã kiểm chứng: chép một file đã có quyền chạy vào đây thì quyền chạy mất ngay). Vì vậy trên máy này: `chmod +x kiem-tra.sh` không có tác dụng thật (phải gọi bằng `bash kiem-tra.sh`); `npm ci` trong `frontend/` cũng lỗi vì không chạy được script cài `esbuild`. Đã xác minh logic hai bước này đúng bằng cách chạy thử trên thư mục tạm ở ổ khác (tmpfs): `npm test -- --watch=false` 10/10 đạt, `npm run build` ra `dist/frontend` bình thường — và bước `docker compose build` (dùng filesystem riêng của Docker) cũng luôn ra ảnh `frontend` đúng. Trên máy người dùng dùng ổ đĩa thường (ext4, ...), `./kiem-tra.sh` sẽ chạy trọn vẹn không cần vòng qua này.
  - Chưa test trên điện thoại thật và chưa dùng khóa `ANTHROPIC_API_KEY` thật.
