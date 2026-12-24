using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;

namespace XuongKenh.Api.Jobs;

/// <summary>Dọn mỗi đêm 03:30: ý tưởng và video xóa mềm quá 30 ngày, việc nền đã xong quá 30 ngày.</summary>
public class CleanupHandler(AppDbContext db, TimeProvider clock) : IJobHandler
{
    public static string Type => "Cleanup";
    public static int MaxAttempts => 3;

    public async Task<object?> RunAsync(JobContext job, CancellationToken ct)
    {
        var limit = clock.GetUtcNow().AddDays(-30);

        job.Report(10, "Dọn ý tưởng và video đã xóa quá 30 ngày");
        var purgedVideos = await db.Videos.IgnoreQueryFilters().Where(x => x.DeletedAt < limit).ExecuteDeleteAsync(ct);
        var purgedIdeas = await db.Ideas.IgnoreQueryFilters().Where(x => x.DeletedAt < limit).ExecuteDeleteAsync(ct);

        job.Report(80, "Dọn việc nền đã xong quá 30 ngày");
        var purgedJobs = await db.Jobs
            .Where(x => x.FinishedAt != null && x.FinishedAt < limit)
            .ExecuteDeleteAsync(ct);

        job.Report(100, "Xong");
        return new { purgedVideos, purgedIdeas, purgedJobs };
    }
}
