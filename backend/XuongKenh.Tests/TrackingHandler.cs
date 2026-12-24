using System.Collections.Concurrent;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Jobs;

namespace XuongKenh.Tests;

/// <summary>Bộ xử lý chỉ dùng để test: ghi lại mỗi lần OnEndedAsync được gọi.</summary>
public sealed class TrackingHandler : IJobHandler
{
    public static string Type => "Tracking";
    public static int MaxAttempts => 2;

    public static readonly ConcurrentDictionary<Guid, JobStatus> Ended = new();

    public record Params(bool Fail);

    public async Task<object?> RunAsync(JobContext job, CancellationToken ct)
    {
        if (job.Payload<Params>().Fail) throw new InvalidOperationException("lỗi giả để test");
        await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        return null;
    }

    public Task OnEndedAsync(JobContext job, JobStatus status, CancellationToken ct)
    {
        Ended[job.Id] = status;
        return Task.CompletedTask;
    }
}
