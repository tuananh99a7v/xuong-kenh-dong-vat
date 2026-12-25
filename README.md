# Xưởng kênh động vật

> Muốn nâng cấp lên bản đầy đủ: đọc `docs/BAT-DAU.md`, rồi chạy lần lượt các tệp trong `prompts/`.

App làm video ngắn về động vật cho TikTok và YouTube Shorts: kho 62 ý tưởng có nguồn, 10 kịch bản viết sẵn, soạn kịch bản theo cảnh, máy nhắc chữ, sổ nguồn cảnh, lịch đăng và số liệu từng nền tảng.

| Phần | Công nghệ |
| --- | --- |
| API | .NET 10 (LTS), Minimal API, EF Core 10, Npgsql |
| Giao diện | Angular 22, signals, không dùng thư viện UI |
| Database | PostgreSQL 18 |
| Chạy | Docker Compose, nginx phục vụ giao diện và chuyển `/api` sang API |

## Chạy bằng Docker

```bash
docker compose up -d --build
```

Mở http://localhost:8080. Lần đầu API tự tạo bảng và nạp dữ liệu mẫu, mất vài giây.

Trong log lần đầu có một dòng `fail` về bảng `__EFMigrationsHistory`. Đó là EF Core dò xem bảng đã có chưa, không phải lỗi.

```bash
docker compose logs -f api      # xem log
docker compose down             # tắt, dữ liệu vẫn còn
docker compose down -v          # tắt và xóa sạch dữ liệu
```

### Đăng nhập

Lần đầu mở app, mở log để lấy mã tạo chủ kênh (8 ký tự):

```bash
docker compose logs api | grep "Mã tạo chủ kênh"
```

Vào `/dang-nhap`, nhập mã này cùng tên đăng nhập, tên hiển thị, mật khẩu (ít nhất 10 ký tự) để tạo tài khoản chủ kênh đầu tiên. Từ chủ kênh, vào Thiết lập để thêm người dùng khác (biên tập viên).

Quên mật khẩu thì đặt lại thẳng trong database, không qua HTTP:

```bash
docker compose exec api dotnet XuongKenh.Api.dll dat-lai-mat-khau <tên đăng nhập>
```

Lệnh hỏi mật khẩu mới ngay trong terminal (không hiện chữ khi gõ). Phiên đăng nhập cũ của người đó hết hiệu lực ngay sau khi đổi.

### Mở trên điện thoại

Mặc định app chỉ mở được trên chính máy chạy nó. Muốn mở từ điện thoại cùng Wi-Fi:

```bash
cp .env.example .env
# sửa WEB_BIND=0.0.0.0 trong .env
docker compose up -d
```

Rồi mở `http://<IP của máy>:8080`. Vẫn cần đăng nhập như trên; đừng mở cổng này ra internet. Chỉ dùng được khi điện thoại cùng Wi-Fi với máy tính.

Muốn mở từ bất kỳ đâu (4G, Wi-Fi ngoài) qua HTTPS thật, xem `docs/HUONG-DAN-DIEN-THOAI.md` (dùng Tailscale).

## Sao lưu và khôi phục

Dịch vụ `backup` tự chạy lúc 02:30 giờ Việt Nam mỗi đêm: sao lưu database (không gồm tệp trong `du-lieu/kho`, chỉ bảng dữ liệu) ra `sao-luu/`, tự đọc lại thử để chắc chắn tệp không bị cụt rồi mới coi là xong, giữ 14 bản mới nhất. Lần đầu chạy (`docker compose up -d`) nếu chưa có bản nào thì sao lưu ngay, không cần đợi tới 02:30.

Chép cả thư mục `du-lieu/` sang ổ khác (USB, ổ mạng...) khi cần sao lưu luôn cả cảnh quay, giọng đã thu, bản dựng — việc này app không tự làm.

Khôi phục một bản:

```bash
./khoi-phuc.sh sao-luu/<tên-tệp>.dump
```

Script tự đọc thử tệp trước (phát hiện tệp hỏng/bị cắt thì dừng ngay, chưa đụng gì), khôi phục vào một database mới để bạn xem số liệu, rồi mới hỏi có đổi tên thay cho database đang dùng không. Không bao giờ tự xóa database cũ — sau khi đổi tên thành công, bản cũ vẫn còn với tên `xuong_kenh_cu_<ngày>`, tự dọn bằng tay khi chắc chắn không cần nữa.

## Nâng cấp

```bash
# 1. Sao lưu trước (xem mục trên) — luôn làm bước này trước khi nâng cấp
# 2. Lấy mã mới
git pull
# 3. Dựng lại và chạy, migration tự áp dụng khi API khởi động
docker compose up -d --build
```

Nâng cấp lỗi, muốn quay lại bản cũ:

```bash
git checkout <commit hoặc tag cũ>
docker compose up -d --build
./khoi-phuc.sh sao-luu/<bản sao lưu trước khi nâng cấp>.dump   # nếu bảng đã đổi không tương thích ngược
```

## Các nút Claude

Không có khóa nào nằm trong mã nguồn. Có hai cách dùng:

- **Không cần khóa (mặc định):** bấm nút, app đưa sẵn câu lệnh để bạn dán vào ứng dụng Claude, rồi dán câu trả lời ngược lại. App tự đọc và điền vào video.
- **Có khóa API:** điền `ANTHROPIC_API_KEY` vào `.env` rồi chạy lại `docker compose up -d`. App gọi thẳng Claude API, tính tiền riêng theo lượng dùng, không nằm trong gói Claude hằng tháng. Đổi model bằng `CLAUDE_MODEL`. Model mặc định lưu dữ liệu gửi lên 30 ngày.

Khóa chỉ nằm ở phía API, trình duyệt không bao giờ thấy. Tệp `.env` đã có trong `.gitignore`.

Ý tưởng Claude tìm và kịch bản Claude viết luôn bị đánh dấu chưa kiểm tra, để bạn đọc lại nguồn trước khi quay.

## Sửa mã

Cần .NET SDK 10 và Node 24.

```bash
docker compose up -d db

cd backend/XuongKenh.Api
dotnet run                      # http://localhost:5080

cd frontend
npm ci
npm start                       # http://localhost:4200, tự chuyển /api sang cổng 5080
```

Khi chạy `dotnet run`, khóa Claude lấy từ biến môi trường `ANTHROPIC_API_KEY`.

Đổi bảng:

```bash
dotnet tool install --global dotnet-ef --version 10.0.16
cd backend/XuongKenh.Api
dotnet ef migrations add TenThayDoi -o Data/Migrations
```

API tự chạy migration khi khởi động.

## Kiểm tra

```bash
cd frontend && npm test -- --watch=false
LOGIN_USERNAME=<tên> LOGIN_PASSWORD=<mật khẩu> node --test tests/api.test.mjs  # cần app đang chạy ở cổng 8080
```

Bài kiểm tra API tạo video và ý tưởng thử rồi tự xóa. Nên chạy khi chưa có dữ liệu thật. Cần đã tạo chủ kênh từ trước (xem mục Đăng nhập).

## Cấu trúc

```
backend/XuongKenh.Api
  Domain/       bảng và kiểu dữ liệu
  Data/         DbContext, migration, nạp dữ liệu mẫu
  Endpoints/    các đường dẫn /api
  Services/     dựng video, xếp lịch, gọi Claude
  Seed/         ideas.json, scripts.json (kiểm chứng ngày 24/12/2026)
frontend/src/app
  core/         gọi API, lưu tự động, các hàm chung
  shared/       thẻ, hộp thoại, máy nhắc chữ
  pages/        kế hoạch, ý tưởng, cảnh quay, kết quả, soạn video
```

- Cảnh, nguồn và ghi công lưu dạng `jsonb`; số liệu từng nền tảng nằm ở bảng `video_posts`.
- Sửa ở hai máy cùng lúc: API so cột `xmin` và trả về 409, giao diện cho chọn giữ bản nào.
- Video và ý tưởng đã xóa giữ lại 30 ngày để hoàn tác, sau đó dọn khi API khởi động.
- Thêm ý vào `Seed/*.json` thì lần khởi động sau app nạp phần còn thiếu, không ghi đè phần đã có.
