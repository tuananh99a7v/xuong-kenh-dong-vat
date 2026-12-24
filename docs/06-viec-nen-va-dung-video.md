# 06. Việc nền và dựng video

## 1. Hàng đợi

- Câu lệnh: `docs/ma-mau/HangDoi.sql`, đã chạy thử với 8 tiến trình cùng lấy 400 việc, không trùng việc nào.
- `JobWorker` là `BackgroundService`. Mỗi vòng thử lấy việc; hết việc thì ngủ 2 giây.
- Hai làn trong một worker: làn nặng (`RenderVideo`) chạy 1 việc một lúc, làn nhẹ (còn lại) chạy 3 việc. Mỗi làn truyền danh sách loại của mình vào `@types`.
- Nhịp tim 20 giây một lần. Nhận `cancel_requested = true` hoặc không thấy dòng nào thì hủy `CancellationToken` của việc đó.
- Bộ xử lý ném `JobRetryException` khi lỗi tạm thời (mạng, 429, 5xx). Lỗi khác là lỗi hẳn. `error` chỉ chứa câu cho người dùng, chi tiết nằm trong log.
- Tắt ứng dụng bình thường: trả việc đang chạy về `Queued` và trừ lại lượt vừa cộng.
- Việc kết thúc không trọn (lỗi hẳn, bị hủy, worker chết) thì gọi `OnEndedAsync`, kể cả khi chính bước dọn hay nút Hủy kết thúc nó. Nhờ vậy tệp không kẹt mãi ở `Processing`, lần đăng không kẹt ở `Uploading`.
- `EnqueueAsync` dùng chung kết nối và giao dịch của `AppDbContext`. Dòng dữ liệu và việc của nó cùng được ghi hoặc cùng không.

```csharp
public interface IJobHandler
{
    static abstract string Type { get; }
    static abstract int MaxAttempts { get; }
    Task<object?> RunAsync(JobContext job, CancellationToken ct);
    // status là Failed hoặc Canceled. Chạy được nhiều lần mà không hỏng gì.
    Task OnEndedAsync(JobContext job, JobStatus status, CancellationToken ct) => Task.CompletedTask;
}
// JobContext: Id, VideoId, Payload<T>(), Report(int phanTram, string buocDangLam)
```

## 2. Các loại việc

| Loại | Làm gì | Làn | Lượt thử | Prompt |
| --- | --- | --- | --- | --- |
| `Echo` | Việc mẫu, chỉ có khi phát triển | nhẹ | 3 | 03 |
| `Cleanup` | Dọn mỗi đêm 03:30 | nhẹ | 3 | 03, 04 |
| `ProcessMedia` | Đọc thông tin tệp, tạo bản xem nhanh và ảnh nhỏ | nhẹ | 2 | 04 |
| `RenderVideo` | Dựng MP4 | nặng | 2 | 07 |
| `ImportFootage` | Tải cảnh từ kho về rồi xử lý như tệp thường | nhẹ | 3 | 08 |
| `SynthesizeVoice` | Đọc bằng giọng máy | nhẹ | 3 | 09 |
| `RefreshTokens` | Gia hạn khóa nền tảng, mỗi ngày 04:00 | nhẹ | 5 | 13 |
| `PublishYouTube` | Tải lên YouTube | nhẹ | 5 | 14 |
| `CheckPublication` | Hỏi trạng thái lần đăng | nhẹ | 3 | 14, 15 |
| `PublishTikTok` | Đẩy vào hộp thư TikTok | nhẹ | 2 | 15 |
| `SyncMetrics` | Lấy số liệu, mỗi ngày 05:00 | nhẹ | 5 | 19 |
| `WeeklyReport` | Báo cáo tuần trước nếu chưa có, 07:00 mỗi ngày | nhẹ | 3 | 20 |
| `SyncQuestions` | Lấy bình luận, mỗi ngày 05:30 | nhẹ | 3 | 22 |

Việc chạy mỗi ngày có dòng trong `recurring_jobs`. Tới giờ thì trong cùng một giao dịch: thêm việc vào `jobs` và đẩy `next_run_at` sang hôm sau. Máy tắt qua giờ thì lần bật sau chạy bù một lần.

## 3. Tiến độ trên màn hình

`GET /api/jobs/events` trả về SSE bằng `TypedResults.ServerSentEvents`. API đọc bảng `jobs` mỗi giây, chỉ khi có người đang nghe, và gửi việc nào đổi. Nghe thêm `LISTEN/NOTIFY` là không cần ở quy mô này.

nginx phải tắt đệm cho đường dẫn này, xem docs/09 mục 3.

## 4. Nhận một tệp

1. Ghi luồng tải lên vào `du-lieu/kho/tam/`, vừa ghi vừa tính SHA-256, quá 500 MB thì dừng.
2. Chạy `ffprobe` để biết ruột thật của tệp. Không tin đuôi tệp hay `Content-Type` trình duyệt gửi.
3. Đổi tên thành `du-lieu/kho/{2 ký tự đầu của mã}/{mã}.{đuôi theo ruột thật}`.
4. Việc `ProcessMedia` tạo bản xem nhanh cao 960 px, H.264, và ảnh nhỏ JPG.
5. Tệp giọng: chạy `FfmpegArgs.NormalizeVoice`, bản WAV đó thay cho bản gốc.

Trình duyệt thu ra WebM/Opus hoặc MP4/AAC tùy máy. FFmpeg đọc được cả hai nên không cần xử lý riêng.

## 5. Tính thời lượng

- Đơn vị là khung hình, 30 khung một giây. Cộng bằng mili giây sẽ lệch dần sau nhiều cảnh.
- Cảnh có giọng: `Subtitles.FramesFor(độ dài giọng, pause_ms)`.
- Cảnh không lời: tổng `duration_ms` của các clip; clip nào để trống thì tính 2 giây.
- Clip để trống `duration_ms` lấp phần còn lại của cảnh. Mỗi cảnh tối đa một clip như vậy và phải đứng cuối.
- Điểm bắt đầu phải nằm trước cuối clip, sai thì chặn xuất, vì FFmpeg sẽ ra 0 khung hình.
- Clip dài hơn cảnh thì cắt. Ngắn hơn thì giữ khung hình cuối và hiện cảnh báo.

## 6. Phụ đề

Thuật toán ở `docs/ma-mau/PhuDe.cs`:

1. Ngắt lời đọc ở dấu câu, đoạn dài chia tiếp, mỗi dòng nhiều nhất 7 tiếng hoặc 34 ký tự.
2. Chia thời gian của cảnh theo số tiếng, dấu câu cộng thêm một chút.
3. Mỗi cảnh tính lại từ đầu nên sai số không dồn sang cảnh sau.

Không cần nhận dạng tiếng nói. Tiếng Việt mỗi tiếng dài gần bằng nhau, còn lời đọc thì đã biết trước.

Vị trí chữ (khung 1080x1920): chữ nhấn mạnh cách mép trên 250 px, phụ đề cách mép dưới 470 px, lề phải 150 px, để chừa chỗ cho nút và mô tả của TikTok, YouTube. Số này là lựa chọn của tài liệu, xem thử trên điện thoại rồi chỉnh.

## 7. Dựng

Tham số FFmpeg ở `docs/ma-mau/DungVideo.cs`, đã chạy thử với FFmpeg 6.1.1, cùng bản với Ubuntu 24.04 trong image .NET 10.

1. Tạo thư mục tạm `du-lieu/kho/tam/dung-{mã việc}`.
2. Mỗi cảnh một đoạn MP4 không tiếng (`Segment`). Đặt tên theo băm của mọi trường trong `ClipInput`, gồm cả `FocusX`, cộng số khung. Ghi ra tên tạm, xong mới đổi tên, để worker chết giữa chừng không để lại đoạn hỏng. Đã có đoạn cùng băm trong `du-lieu/kho/doan/` thì dùng lại và cập nhật giờ sửa tệp, để việc dọn biết đoạn còn dùng.
3. Ghi tệp danh sách, phụ đề ASS, chép phông vào `fonts/` trong thư mục tạm.
4. Chạy `Final`: nối cảnh, ghi chữ, trộn giọng với nhạc, chuẩn âm lượng.
5. Kiểm tra bằng `ffprobe`: đúng số khung, đúng kích thước, có tiếng. Sai thì việc lỗi, không đưa tệp hỏng cho người dùng.
6. Chuyển tệp vào kho với loại `Render`, xóa thư mục tạm.

Tiến độ: đọc dòng `frame=` từ `-progress pipe:1`, chia cho tổng khung. Các đoạn chiếm 60%, bước cuối chiếm 40%.

`RenderInputs` là bản chụp mọi thứ ảnh hưởng tới hình và tiếng, nằm trong `payload` của việc. Dựng chỉ đọc bản chụp này, không đọc lại video, để sửa kịch bản giữa chừng không làm lẫn. `input_hash` là SHA-256 của nó. Hai lần xuất cùng băm và cùng loại thì trả về bản cũ.

Hủy: gọi `Process.Kill(entireProcessTree: true)`, chờ thoát, xóa thư mục tạm.

## 8. Dọn mỗi đêm

- Thư mục tạm quá 1 ngày, đoạn dựng không dùng quá 14 ngày.
- Bản nháp quá 14 ngày. Bản cuối không tự xóa.
- Tệp đã xóa mềm quá 30 ngày và không còn được dùng.
- Dòng giọng, clip của cảnh không còn, khi video đã 7 ngày không sửa.
- Việc nền đã xong quá 30 ngày.
