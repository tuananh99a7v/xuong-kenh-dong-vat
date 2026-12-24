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

## 02, 24/12/2026: kênh và mã cảnh

- Tệp chính: `Domain/Entities.cs`, `Domain/Values.cs` (`Scene.Id`), `Data/AppDbContext.cs`, `Data/Migrations/20261224092009_ChannelsAndSceneIds.cs`, `Endpoints/ChannelEndpoints.cs`, `Endpoints/VideoEndpoints.cs`, `Endpoints/AiEndpoints.cs`, `Endpoints/Contracts.cs`, `Services/VideoFactory.cs`, `Services/ScheduleService.cs`, `Services/Ai/AiPrompts.cs`, `Services/Ai/AiAnswers.cs`, `Data/DbInitializer.cs`; phía giao diện: `core/models.ts`, `core/api.ts`, `core/store.ts`, `core/assistant.ts`, `core/id.ts` (mới), `pages/plan.ts/.html`, `pages/video-editor.ts/.html`, `shared/teleprompter.ts`, `app.html`.
- Chụp database trước bằng `sao-luu/truoc-prompt-02.dump` theo `docs/BAT-DAU.md`.
- `ChannelSettings` (một dòng) đổi thành bảng `channels` (có `Id`, `CreatedAt`, `ArchivedAt` để dành cho việc lưu trữ ở prompt 21). `Video` thêm `ChannelId` bắt buộc, khóa ngoại `RESTRICT`. `Scene` thêm `Guid Id`.
- Migration `ChannelsAndSceneIds` viết tay theo đúng thứ tự `docs/schema/02-kenh-va-ma-canh.sql`: tạo bảng `channels` → chuyển dữ liệu từ `channel_settings` (hoặc tạo một kênh trống nếu chưa có) → xóa bảng cũ → thêm cột `channel_id` (cho phép rỗng trước, gán giá trị, rồi mới đặt `NOT NULL`) → sinh mã mới cho từng phần tử trong `videos.scenes` và `script_templates.scenes` bằng SQL thô. Đã áp dụng thật trên database dev (37 video, có cả video đã xóa mềm) và kiểm tra bằng tay: đủ 1 kênh, mọi cảnh có `Id`, không mã nào trùng, thứ tự và chữ của cảnh giữ nguyên.
- `VideoFactory`, `AiAnswers.Script`, `DbInitializer` đều sinh `Guid.CreateVersion7()` cho cảnh mới; `Scene.Copy()` cũng vậy nên hai video từ cùng một kịch bản không chung mã cảnh.
- API: `GET/PUT /api/channels`, bỏ `/api/settings`; `GET /api/videos`, `/api/stats` nhận `channelId` tùy chọn; `POST /api/videos`, `POST /api/schedule`, `POST /api/ai/prompt|run` bắt buộc `channelId`. `PUT /api/videos/{id}` tự sinh mã cho cảnh có `Id` rỗng và trả 400 (`ValidationProblem`) khi hai cảnh trong cùng video trùng mã.
- Giao diện: `Store.channel` giữ kênh đầu tiên (chưa có màn chọn kênh, để dành prompt 21); `Store.createVideo`/`schedule` tự lấy `channel().id`, `Assistant.ask` tự thêm `channelId` vào mọi yêu cầu Claude nên các trang gọi như cũ. Cảnh mới tạo ở giao diện dùng `newId()` (UUID v4 từ `crypto.getRandomValues`, không dùng `crypto.randomUUID()` vì thiếu khi mở bằng IP không HTTPS). `@for` cảnh dùng `track s.id`.
- Test mới: `backend/XuongKenh.Tests/MigrationTests.cs` (dựng database ở `InitialCreate`, chèn dữ liệu kiểu cũ, chạy migration mới, kiểm tra không mất dữ liệu và mã cảnh không trùng), thêm 3 test vào `ApiTests.cs`. `tests/api.test.mjs` cập nhật toàn bộ theo API mới, thêm kiểm tra mã cảnh (sinh mới, giữ nguyên khi lưu/đọc lại, hai video cùng kịch bản không chung mã, từ chối khi trùng mã). `dotnet test` chạy hai lần liên tiếp đều đạt (7/7), không còn database test sót lại.
- Việc còn nợ: như prompt 01 đã ghi, bước `npm test`/`npm run build` trong `kiem-tra.sh` vẫn phải xác minh qua bản sao trên ổ khác (tmpfs) vì ổ `fuseblk` của máy này không giữ được bit thực thi; đã xác minh lại 10/10 test giao diện đạt và `ng build` ra bình thường sau các đổi ở prompt này.

## 03, 24/12/2026: việc nền có tiến độ

- Tệp chính: `Jobs/JobQueue.cs` (9 câu lệnh của `docs/ma-mau/HangDoi.sql` qua Npgsql), `Jobs/IJobHandler.cs`, `Jobs/JobWorker.cs`, `Jobs/RecurringScheduler.cs`, `Jobs/EchoHandler.cs`, `Jobs/CleanupHandler.cs`, `Endpoints/JobEndpoints.cs`, `Data/Migrations/*_Jobs.cs`, `Program.cs` (biến `APP_ROLE`), `docker-compose.yml` (dịch vụ `worker`), `frontend/nginx.conf` (khối cho `/api/jobs/events`); giao diện: `core/jobs.ts`, `pages/jobs.ts/.html`, `app.html` (chấm báo việc đang chạy).
- Bảng `jobs`, `recurring_jobs` theo đúng `docs/schema/03-viec-nen.sql`. `JobHandlerInfo.Create` trả `object` thay vì `IJobHandler`: interface có `static abstract` member không dùng làm type argument được (CS8920), gọi `CreateHandler()` để ép kiểu lại.
- `APP_ROLE`: `api` nhận HTTP + chạy migration (không chạy việc nền); `worker` chỉ phục vụ `/api/health`, tự chờ hết migration rồi mới lấy việc; `all` (mặc định `dotnet run`) làm cả hai. `GET /api/health` trả thêm `role`.
- `JobWorker`: hai làn (nặng 1 việc, nhẹ 3 việc chạy song song), nhịp tim 20 giây vừa gia hạn khóa vừa đọc `cancel_requested` để hủy `CancellationToken` của việc đang chạy; dọn việc chết (`ReapDeadAsync`) chạy mỗi phút; tắt bình thường thì trả các việc đang ôm về `Queued` qua `ReleaseAsync` mà không chờ việc chạy xong. `OnEndedAsync` gọi sau lỗi hẳn, sau khi hủy, và từ việc bị dọn vì chết.
- `Echo` chỉ đăng ký khi `Development`. `Cleanup` (03:30 giờ Việt Nam) nhận luôn phần dọn 30 ngày từng nằm trong `DbInitializer` (video, ý tưởng xóa mềm) và dọn thêm việc nền đã xong quá 30 ngày. `RecurringScheduler.NextRun` tính giờ Việt Nam qua `TimeZoneInfo`; sửa một lỗi thật khi viết test: múi giờ +07:00 không gửi thẳng cho Npgsql được (`timestamptz` chỉ nhận offset 0), phải gọi `.ToUniversalTime()`.
- Lỗi thật khác bắt được khi chạy test: `INSERT` trong `EnqueueAsync` thiếu cột `progress/message/error/cancel_requested` (không có default ở DB, chỉ có default phía C#) nên insert đầu tiên lúc nào cũng lỗi 23502; và gọi `TypedResults.ServerSentEvents(..., eventType: "job")` bị trình biên dịch chọn nhầm overload nên bọc thêm một lớp JSON quanh `SseItem` thay vì chỉ gửi `JobDto` — xác nhận lại bằng `curl -N` sau khi sửa.
- Test: `JobQueueTests.cs` (4 "worker" lấy 200 việc không trùng/sót, việc quá hạn khóa lấy lại được rồi hết lượt thành `Failed`, lỗi tạm thời chờ lâu hơn lỗi hẳn, `RecurringScheduler.NextRun` đúng giờ VN và tự nhảy sang hôm sau), `JobBehaviorTests.cs` (dùng `JobTestFactory` thêm `TrackingHandler` chỉ để test: lỗi hẳn và hủy việc đều gọi `OnEndedAsync` đúng trạng thái; hủy việc Echo rồi chạy lại chạy tới hết chứ không bị hủy ngay). `ApiFactory` đổi tên database ngẫu nhiên mỗi instance để các lớp test chạy song song không giẫm chân nhau (lỗi gặp phải khi viết test).
- Tay kiểm: dựng `docker-compose.override.yml` tạm đặt `Development`, xếp việc `Echo` 60 giây qua `/api/dev/echo`, `docker compose kill worker` giữa chừng rồi bật lại — việc tự chạy lại và xong trong khoảng 3 phút (thực đo ~170 giây). `curl -N localhost:8080/api/jobs/events` nhận sự kiện ngay sau khi sửa lỗi overload, không dồn cục. `docker compose exec worker` đọc được `tzdata` Asia/Ho_Chi_Minh.
- Việc còn nợ:
  - Chưa có test tự động cho đúng đường "worker chết" gọi `OnEndedAsync` (nhánh thứ ba trong ba đường kết thúc) vì phải chờ đúng 1 phút của vòng dọn thật; đã kiểm tay qua bước `docker compose kill worker` ở trên và `JobQueueTests` đã kiểm riêng phần `ReapDeadAsync` trả về `Failed`.
  - Giống các prompt trước: `npm test`/`npm run build`/`dotnet run` không chạy trực tiếp được trên ổ `fuseblk` của máy này (thiếu bit thực thi); đã xác minh `npm test`/`npm run build` qua bản sao tmpfs (10/10 đạt), còn `dotnet run` thì xác minh tương đương bằng cấu hình Docker `api`+`worker` tách vai trò thật (rộng hơn `dotnet run` một vai trò `all`).
