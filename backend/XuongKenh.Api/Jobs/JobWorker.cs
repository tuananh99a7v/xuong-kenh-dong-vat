using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Jobs;

/// <summary>Lấy việc, chạy, báo nhịp tim, dừng khi bị hủy, trả việc lại khi tắt bình thường.</summary>
public sealed class JobWorker(IServiceScopeFactory scopeFactory, JobHandlerRegistry registry, ILogger<JobWorker> logger) : BackgroundService
{
    public static readonly string WorkerId = $"{Environment.MachineName}-{Environment.ProcessId}";
    private static readonly TimeSpan HeartbeatEvery = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan PollEvery = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ReapEvery = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<Guid, byte> running = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await WaitForMigrationsAsync(stoppingToken);

        _ = ReapLoopAsync(stoppingToken);
        _ = SlotLoopAsync(JobLane.Heavy, stoppingToken);
        _ = SlotLoopAsync(JobLane.Light, stoppingToken);
        _ = SlotLoopAsync(JobLane.Light, stoppingToken);
        _ = SlotLoopAsync(JobLane.Light, stoppingToken);

        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Host đang tắt bình thường.
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var queue = scope.ServiceProvider.GetRequiredService<JobQueue>();
        foreach (var id in running.Keys.ToArray())
            await queue.ReleaseAsync(id, WorkerId, CancellationToken.None);
    }

    private async Task WaitForMigrationsAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if ((await db.Database.GetPendingMigrationsAsync(ct)).Any() is false) return;
            logger.LogInformation("Chờ migration chạy xong trước khi lấy việc");
            await DelayAsync(TimeSpan.FromSeconds(2), ct);
        }
    }

    private async Task SlotLoopAsync(JobLane lane, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var types = registry.TypesFor(lane);
            if (types.Length == 0)
            {
                await DelayAsync(PollEvery, ct);
                continue;
            }

            await using var scope = scopeFactory.CreateAsyncScope();
            Job? job;
            try
            {
                job = await scope.ServiceProvider.GetRequiredService<JobQueue>().ClaimAsync(types, WorkerId, ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Lấy việc lỗi");
                await DelayAsync(PollEvery, ct);
                continue;
            }

            if (job is null)
            {
                await DelayAsync(PollEvery, ct);
                continue;
            }

            running[job.Id] = 0;
            try
            {
                await RunJobAsync(job, scope.ServiceProvider, ct);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Chạy việc {Type} lỗi", job.Type);
            }
            finally
            {
                running.TryRemove(job.Id, out _);
            }
        }
    }

    private async Task RunJobAsync(Job job, IServiceProvider services, CancellationToken hostStopping)
    {
        var queue = services.GetRequiredService<JobQueue>();
        var context = new JobContext(job.Id, job.VideoId, job.Payload);
        var info = registry.Find(job.Type);
        if (info is null)
        {
            await queue.FailAsync(job.Id, WorkerId, retry: false, "Không rõ loại việc, bạn báo cho người phát triển nhé", CancellationToken.None);
            return;
        }

        using var jobCts = new CancellationTokenSource();
        using var heartbeatStop = new CancellationTokenSource();
        var heartbeat = HeartbeatLoopAsync(queue, job.Id, context, jobCts, heartbeatStop.Token);

        object? result = null;
        Exception? failure = null;
        var canceled = false;
        try
        {
            result = await info.CreateHandler(services).RunAsync(context, jobCts.Token);
        }
        catch (OperationCanceledException) when (jobCts.IsCancellationRequested)
        {
            canceled = true;
        }
        catch (Exception ex)
        {
            failure = ex;
            if (ex is not JobRetryException) logger.LogError(ex, "Việc {Type} lỗi", job.Type);
        }
        finally
        {
            await heartbeatStop.CancelAsync();
            await heartbeat;
        }

        if (canceled)
        {
            await queue.MarkCanceledAsync(job.Id, WorkerId, CancellationToken.None);
            await EndedAsync(info, context, JobStatus.Canceled, services);
            return;
        }

        if (failure is not null)
        {
            var retry = failure is JobRetryException;
            var message = retry ? failure.Message : "Việc gặp lỗi, bạn thử lại nhé";
            var status = await queue.FailAsync(job.Id, WorkerId, retry, message, CancellationToken.None);
            if (status == JobStatus.Failed) await EndedAsync(info, context, JobStatus.Failed, services);
            return;
        }

        await queue.CompleteAsync(job.Id, WorkerId, result, CancellationToken.None);
    }

    private async Task HeartbeatLoopAsync(JobQueue queue, Guid id, JobContext context, CancellationTokenSource jobCts, CancellationToken stop)
    {
        try
        {
            while (!stop.IsCancellationRequested)
            {
                await Task.Delay(HeartbeatEvery, stop);
                var (progress, message) = context.Snapshot();
                var cancelRequested = await queue.HeartbeatAsync(id, WorkerId, progress, message, CancellationToken.None);
                if (cancelRequested is null or true)
                {
                    await jobCts.CancelAsync();
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Việc đã xong, không cần nhịp tim nữa.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Nhịp tim việc lỗi");
        }
    }

    private async Task ReapLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var dead = await scope.ServiceProvider.GetRequiredService<JobQueue>().ReapDeadAsync(ct);
                foreach (var job in dead)
                {
                    var info = registry.Find(job.Type);
                    if (info is not null) await EndedAsync(info, new JobContext(job.Id, job.VideoId, job.Payload), job.Status, scope.ServiceProvider);
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Dọn việc chết lỗi");
            }
            await DelayAsync(ReapEvery, ct);
        }
    }

    private async Task EndedAsync(JobHandlerInfo info, JobContext context, JobStatus status, IServiceProvider services)
    {
        try
        {
            await info.CreateHandler(services).OnEndedAsync(context, status, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "OnEndedAsync lỗi cho việc {Type}", info.Type);
        }
    }

    private static async Task DelayAsync(TimeSpan delay, CancellationToken ct)
    {
        try { await Task.Delay(delay, ct); } catch (OperationCanceledException) { }
    }
}
