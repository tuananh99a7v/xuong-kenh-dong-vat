using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;

namespace XuongKenh.Api.Jobs;

/// <summary>Việc chạy mỗi ngày theo giờ Việt Nam: tới giờ thì thêm việc vào jobs và đẩy next_run_at sang hôm sau.</summary>
public sealed class RecurringScheduler(IServiceScopeFactory scopeFactory, ILogger<RecurringScheduler> logger) : BackgroundService
{
    private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(30);
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await TickAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Xếp việc hằng ngày lỗi");
            }
            try { await Task.Delay(CheckEvery, stoppingToken); } catch (OperationCanceledException) { return; }
        }
    }

    private async Task TickAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var queue = scope.ServiceProvider.GetRequiredService<JobQueue>();
        var now = clock.GetUtcNow();

        var due = await db.RecurringJobs.Where(x => x.IsEnabled && x.NextRunAt <= now).ToListAsync(ct);
        foreach (var job in due)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await queue.EnqueueAsync(job.Type, new { }, dedupeKey: $"{job.Type}:{job.NextRunAt:yyyy-MM-dd}", runAt: now, ct: ct);
            job.NextRunAt = NextRun(job.TimeOfDay, now);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
    }

    /// <summary>Lần chạy tiếp theo của một giờ trong ngày theo giờ Việt Nam, luôn ở tương lai so với now.
    /// Máy tắt qua giờ thì lần tính lại này tự nhảy sang hôm sau, nên chỉ chạy bù đúng một lần.</summary>
    public static DateTimeOffset NextRun(TimeOnly timeOfDay, DateTimeOffset now)
    {
        var local = TimeZoneInfo.ConvertTime(now, Zone).DateTime;
        var candidate = new DateTime(local.Year, local.Month, local.Day, timeOfDay.Hour, timeOfDay.Minute, timeOfDay.Second, DateTimeKind.Unspecified);
        if (candidate <= local) candidate = candidate.AddDays(1);
        // Npgsql chỉ nhận timestamptz có offset 0 (UTC).
        return new DateTimeOffset(candidate, Zone.GetUtcOffset(candidate)).ToUniversalTime();
    }
}
