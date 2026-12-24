using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Media;
using XuongKenh.Api.Services.Render;

namespace XuongKenh.Api.Jobs;

public record RenderVideoPayload(Guid RenderId, RenderInputs Inputs);

/// <summary>Dựng MP4 theo docs/06 mục 7: mỗi cảnh một đoạn (dùng lại nếu đã có cùng băm), rồi nối, ghi chữ,
/// trộn giọng với nhạc. Chỉ đọc bản chụp RenderInputs trong payload, không đọc lại video.</summary>
public class RenderVideoHandler(AppDbContext db, IMediaStore store, TimeProvider clock) : IJobHandler
{
    public static string Type => "RenderVideo";
    public static int MaxAttempts => 2;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<object?> RunAsync(JobContext job, CancellationToken ct)
    {
        var payload = job.Payload<RenderVideoPayload>();
        var inputs = payload.Inputs;
        var tempDir = Path.Combine(store.TempDirectory, $"dung-{job.Id:N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var totalFrames = inputs.Scenes.Sum(s => s.Frames);
            var sceneCount = inputs.Scenes.Count;
            List<string> segmentPaths = [];

            for (var i = 0; i < sceneCount; i++)
            {
                ct.ThrowIfCancellationRequested();
                var scene = inputs.Scenes[i];
                var baseProgress = 60 * i / sceneCount;
                var nextProgress = 60 * (i + 1) / sceneCount;
                job.Report(baseProgress, $"Đang dựng cảnh {i + 1} trên {sceneCount}");

                var clips = scene.Clips
                    .Select(c => new ClipInput(store.Resolve(c.RelativePath), c.IsImage, c.InMs, c.Frames, c.Fit, c.FocusX))
                    .ToList();
                var segmentPath = Path.Combine(store.SegmentsDirectory, $"{HashSegment(clips)}.mp4");

                if (File.Exists(segmentPath))
                {
                    // Cập nhật giờ sửa để Cleanup biết đoạn này còn dùng, không phải đoạn mồ côi quá 14 ngày.
                    File.SetLastWriteTimeUtc(segmentPath, clock.GetUtcNow().UtcDateTime);
                }
                else
                {
                    var sceneFrames = Math.Max(1, scene.Frames);
                    // FFmpeg chọn định dạng ra theo đuôi tệp: phải để tên tạm kết thúc bằng ".mp4", không
                    // phải ".tmp", nếu không FFmpeg không đoán được định dạng và không ghi được gì cả.
                    var tempSegment = Path.Combine(store.SegmentsDirectory, $"tam-{job.Id:N}-{Path.GetFileName(segmentPath)}");
                    await Ffmpeg.RunAsync(FfmpegArgs.Segment(clips, tempSegment), ct, frame =>
                        job.Report(baseProgress + (nextProgress - baseProgress) * Math.Clamp(frame, 0, sceneFrames) / sceneFrames,
                            $"Đang dựng cảnh {i + 1} trên {sceneCount}"));
                    // Ghi ra tên tạm rồi đổi tên, để worker chết giữa chừng không để lại đoạn hỏng.
                    File.Move(tempSegment, segmentPath, overwrite: true);
                }
                segmentPaths.Add(segmentPath);
            }

            job.Report(60, "Đang ghép và xuất bản cuối");
            await File.WriteAllLinesAsync(Path.Combine(tempDir, "danh-sach.txt"),
                segmentPaths.Select(p => $"file '{p}'"), ct);

            var fontsSource = Path.Combine(AppContext.BaseDirectory, "fonts");
            var fontsDir = Path.Combine(tempDir, "fonts");
            Directory.CreateDirectory(fontsDir);
            foreach (var font in Directory.EnumerateFiles(fontsSource))
                File.Copy(font, Path.Combine(fontsDir, Path.GetFileName(font)));

            var timedForSubtitles = inputs.Scenes.Select(s => new TimedScene(s.Narration, s.OnScreenText, s.VoiceMs, s.Frames)).ToList();
            var timedForBurn = inputs.Scenes
                .Select(s => new TimedScene(s.Narration, inputs.ShowOnScreenText ? s.OnScreenText : "", s.VoiceMs, s.Frames)).ToList();
            var cuesToBurn = inputs.ShowSubtitles ? Subtitles.Build(timedForBurn) : [];
            await File.WriteAllTextAsync(Path.Combine(tempDir, "phu-de.ass"), Subtitles.ToAss(timedForBurn, cuesToBurn), ct);

            var voices = inputs.Scenes.Select(s => s.VoiceRelativePath is null ? null : store.Resolve(s.VoiceRelativePath)).ToList();
            var frames = inputs.Scenes.Select(s => s.Frames).ToList();
            var musicPath = inputs.MusicRelativePath is null ? null : store.Resolve(inputs.MusicRelativePath);

            await Ffmpeg.RunAsync(
                FfmpegArgs.Final("danh-sach.txt", voices, frames, "phu-de.ass", musicPath, inputs.MusicDb,
                    inputs.Profile == RenderProfile.Draft, "ra.mp4"),
                ct,
                frame => job.Report(60 + 40 * Math.Clamp(frame, 0, totalFrames) / Math.Max(1, totalFrames), "Đang ghép và xuất bản cuối"),
                workingDirectory: tempDir);

            job.Report(95, "Đang kiểm tra tệp vừa dựng");
            var outputPath = Path.Combine(tempDir, "ra.mp4");
            var check = await Ffmpeg.ProbeRenderAsync(outputPath, ct);
            if (check.Width != 1080 || check.Height != 1920 || check.Frames != totalFrames || check.AudioSampleRate != 48000)
                throw new MediaException($"Tệp dựng ra sai định dạng: {check.Width}x{check.Height}, {check.Frames} khung, {check.AudioSampleRate} Hz");

            var render = await db.Renders.FirstOrDefaultAsync(x => x.Id == payload.RenderId, ct);
            if (render is null) return null; // Video hoặc bản dựng đã bị xóa giữa chừng.

            var now = clock.GetUtcNow();
            var assetId = Guid.CreateVersion7(now);
            var relative = store.RelativePath(assetId, "", "mp4");
            var finalPath = store.Resolve(relative);
            Directory.CreateDirectory(Path.GetDirectoryName(finalPath)!);
            File.Move(outputPath, finalPath);

            db.MediaAssets.Add(new MediaAsset
            {
                Id = assetId, Kind = MediaKind.Video, Origin = MediaOrigin.Render, Status = MediaStatus.Ready,
                Title = $"{(inputs.Profile == RenderProfile.Draft ? "Nháp" : "Bản cuối")} {render.VideoId:N}",
                FilePath = relative, ContentType = "video/mp4", Bytes = new FileInfo(finalPath).Length,
                Width = check.Width, Height = check.Height, DurationMs = Subtitles.ToMs(totalFrames), CreatedAt = now,
            });
            render.AssetId = assetId;
            render.SubtitlesSrt = Subtitles.ToSrt(Subtitles.Build(timedForSubtitles));
            await db.SaveChangesAsync(ct);

            job.Report(100, "Xong");
            return new { assetId };
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    public Task OnEndedAsync(JobContext job, JobStatus status, CancellationToken ct)
    {
        // Lưới an toàn thứ hai: RunAsync đã tự xóa thư mục tạm của nó trong finally, phòng khi việc kết thúc
        // theo đường khác (worker chết) mà finally không kịp chạy.
        var tempDir = Path.Combine(store.TempDirectory, $"dung-{job.Id:N}");
        if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        return Task.CompletedTask;
    }

    private static string HashSegment(IReadOnlyList<ClipInput> clips) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(clips, Json))));
}
