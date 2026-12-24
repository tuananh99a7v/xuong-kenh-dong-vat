using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Media;

namespace XuongKenh.Api.Jobs;

public record ProcessMediaPayload(Guid MediaId);

/// <summary>Đọc thông tin tệp, tạo bản xem nhanh cao 960px (H.264) và ảnh nhỏ JPG.</summary>
public class ProcessMediaHandler(AppDbContext db, IMediaStore store) : IJobHandler
{
    public static string Type => "ProcessMedia";
    public static int MaxAttempts => 2;

    public async Task<object?> RunAsync(JobContext job, CancellationToken ct)
    {
        var mediaId = job.Payload<ProcessMediaPayload>().MediaId;
        var media = await db.MediaAssets.FirstOrDefaultAsync(x => x.Id == mediaId, ct);
        if (media is null) return null;
        var sourcePath = store.Resolve(media.FilePath);

        try
        {
            if (media.Kind == MediaKind.Video)
            {
                job.Report(20, "Dựng bản xem nhanh");
                var previewRelative = store.RelativePath(media.Id, "-preview", "mp4");
                await Ffmpeg.RunAsync([
                    "-y", "-i", sourcePath, "-vf", "scale=-2:960", "-c:v", "libx264", "-preset", "veryfast",
                    "-crf", "26", "-c:a", "aac", "-b:a", "128k", "-movflags", "+faststart", store.Resolve(previewRelative),
                ], ct);
                media.PreviewPath = previewRelative;

                job.Report(70, "Tạo ảnh nhỏ");
                var thumbRelative = store.RelativePath(media.Id, "-thumb", "jpg");
                await Ffmpeg.RunAsync(["-y", "-ss", "1", "-i", sourcePath, "-frames:v", "1", "-vf", "scale=480:-2", store.Resolve(thumbRelative)], ct);
                media.ThumbPath = thumbRelative;
            }
            else if (media.Kind == MediaKind.Image)
            {
                job.Report(50, "Tạo ảnh nhỏ");
                var thumbRelative = store.RelativePath(media.Id, "-thumb", "jpg");
                await Ffmpeg.RunAsync(["-y", "-i", sourcePath, "-vf", "scale=480:-2", store.Resolve(thumbRelative)], ct);
                media.ThumbPath = thumbRelative;
            }

            media.Status = MediaStatus.Ready;
        }
        catch (MediaException ex)
        {
            store.Delete(media.FilePath);
            media.Status = MediaStatus.Failed;
            media.Error = ex.Message;
        }

        job.Report(100, "Xong");
        await db.SaveChangesAsync(ct);
        return null;
    }

    public async Task OnEndedAsync(JobContext job, JobStatus status, CancellationToken ct)
    {
        var mediaId = job.Payload<ProcessMediaPayload>().MediaId;
        var media = await db.MediaAssets.FirstOrDefaultAsync(x => x.Id == mediaId, ct);
        if (media is null || media.Status != MediaStatus.Processing) return;
        media.Status = MediaStatus.Failed;
        media.Error = "Xử lý tệp bị dừng giữa chừng, bạn tải lên lại nhé";
        await db.SaveChangesAsync(ct);
    }
}
