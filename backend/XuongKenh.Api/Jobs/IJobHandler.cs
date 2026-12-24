using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Jobs;

/// <summary>Làn nặng (RenderVideo) chạy một việc một lúc, làn nhẹ chạy ba việc.</summary>
public enum JobLane { Light, Heavy }

public interface IJobHandler
{
    static abstract string Type { get; }
    static abstract int MaxAttempts { get; }
    Task<object?> RunAsync(JobContext job, CancellationToken ct);
    /// <summary>status là Failed hoặc Canceled. Chạy được nhiều lần mà không hỏng gì.</summary>
    Task OnEndedAsync(JobContext job, JobStatus status, CancellationToken ct) => Task.CompletedTask;
}

/// <summary>Lỗi tạm thời (mạng, 429, 5xx): việc được xếp lại, chờ lâu dần. Lỗi khác là lỗi hẳn, dừng luôn.</summary>
public class JobRetryException(string message) : Exception(message);

/// <summary>Mọi thứ một bộ xử lý cần để chạy và báo tiến độ.</summary>
public sealed class JobContext(Guid id, Guid? videoId, string payloadJson)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly Lock sync = new();
    private string message = "";
    private int progress;

    public Guid Id { get; } = id;
    public Guid? VideoId { get; } = videoId;

    public T Payload<T>() => JsonSerializer.Deserialize<T>(payloadJson, Json)!;

    public void Report(int percent, string step)
    {
        lock (sync)
        {
            progress = Math.Clamp(percent, 0, 100);
            message = step;
        }
    }

    public (int Progress, string Message) Snapshot()
    {
        lock (sync) return (progress, message);
    }
}

/// <summary>Khai báo một loại việc: tên, số lượt thử, làn chạy, và cách tạo bộ xử lý từ DI.
/// Create trả về object vì interface có static abstract member không dùng làm type argument được (CS8920).</summary>
public sealed record JobHandlerInfo(string Type, int MaxAttempts, JobLane Lane, Func<IServiceProvider, object> Create)
{
    public IJobHandler CreateHandler(IServiceProvider services) => (IJobHandler)Create(services);
}

public static class JobHandlers
{
    public static JobHandlerInfo Describe<THandler>(JobLane lane) where THandler : class, IJobHandler =>
        new(THandler.Type, THandler.MaxAttempts, lane, sp => sp.GetRequiredService<THandler>());
}

/// <summary>Toàn bộ loại việc worker này biết làm, tra theo tên hoặc theo làn.</summary>
public sealed class JobHandlerRegistry(IEnumerable<JobHandlerInfo> handlers)
{
    private readonly Dictionary<string, JobHandlerInfo> byType = handlers.ToDictionary(x => x.Type);

    public string[] TypesFor(JobLane lane) => [.. byType.Values.Where(x => x.Lane == lane).Select(x => x.Type)];
    public JobHandlerInfo? Find(string type) => byType.GetValueOrDefault(type);
}
