using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Services.Media;

namespace XuongKenh.Api.Jobs;

/// <summary>Dọn mỗi đêm 03:30: ý tưởng, video và tệp xóa mềm quá 30 ngày, việc nền đã xong quá 30 ngày,
/// thư mục tạm quá 1 ngày.</summary>
public class CleanupHandler(AppDbContext db, IMediaStore store, TimeProvider clock) : IJobHandler
{
    public static string Type => "Cleanup";
    public static int MaxAttempts => 3;

    public async Task<object?> RunAsync(JobContext job, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var limit = now.AddDays(-30);

        job.Report(10, "Dọn ý tưởng và video đã xóa quá 30 ngày");
        var purgedVideos = await db.Videos.IgnoreQueryFilters().Where(x => x.DeletedAt < limit).ExecuteDeleteAsync(ct);
        var purgedIdeas = await db.Ideas.IgnoreQueryFilters().Where(x => x.DeletedAt < limit).ExecuteDeleteAsync(ct);

        job.Report(40, "Dọn tệp đã xóa quá 30 ngày và không còn dùng");
        var deletedMedia = await db.MediaAssets.IgnoreQueryFilters().Where(x => x.DeletedAt < limit).ToListAsync(ct);
        var purgedMedia = 0;
        foreach (var media in deletedMedia)
        {
            if ((await MediaUsage.VideosUsingAsync(db, media.Id, ct)).Count > 0) continue;
            store.Delete(media.FilePath);
            store.Delete(media.PreviewPath);
            store.Delete(media.ThumbPath);
            db.MediaAssets.Remove(media);
            purgedMedia++;
        }
        await db.SaveChangesAsync(ct);

        job.Report(60, "Dọn giọng và clip trỏ tới cảnh không còn");
        var staleLimit = now.AddDays(-7);
        var untouchedVideos = await db.Videos.AsNoTracking().Where(x => x.UpdatedAt < staleLimit).Select(x => new { x.Id, x.Scenes }).ToListAsync(ct);
        var purgedOrphans = 0;
        foreach (var video in untouchedVideos)
        {
            var validSceneIds = video.Scenes.Select(x => x.Id).ToHashSet();
            purgedOrphans += await db.VoiceTakes.Where(x => x.VideoId == video.Id && !validSceneIds.Contains(x.SceneId)).ExecuteDeleteAsync(ct);
            purgedOrphans += await db.SceneClips.Where(x => x.VideoId == video.Id && !validSceneIds.Contains(x.SceneId)).ExecuteDeleteAsync(ct);
        }

        job.Report(70, "Dọn thư mục tạm quá 1 ngày");
        var purgedTemp = 0;
        var tempLimit = now.AddDays(-1);
        foreach (var path in Directory.EnumerateFiles(store.TempDirectory))
        {
            if (File.GetLastWriteTimeUtc(path) >= tempLimit.UtcDateTime) continue;
            File.Delete(path);
            purgedTemp++;
        }

        job.Report(90, "Dọn việc nền đã xong quá 30 ngày");
        var purgedJobs = await db.Jobs
            .Where(x => x.FinishedAt != null && x.FinishedAt < limit)
            .ExecuteDeleteAsync(ct);

        job.Report(100, "Xong");
        return new { purgedVideos, purgedIdeas, purgedMedia, purgedOrphans, purgedTemp, purgedJobs };
    }
}
