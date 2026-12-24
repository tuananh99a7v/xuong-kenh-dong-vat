namespace XuongKenh.Api.Jobs;

/// <summary>Việc mẫu để thử hàng đợi: đếm tới n giây, báo tiến độ. Chỉ đăng ký khi Development.</summary>
public class EchoHandler : IJobHandler
{
    public static string Type => "Echo";
    public static int MaxAttempts => 3;

    public record Params(int Seconds);

    public async Task<object?> RunAsync(JobContext job, CancellationToken ct)
    {
        var seconds = Math.Clamp(job.Payload<Params>().Seconds, 1, 3600);
        for (var i = 1; i <= seconds; i++)
        {
            await Task.Delay(TimeSpan.FromSeconds(1), ct);
            job.Report(i * 100 / seconds, $"Đã chạy {i}/{seconds} giây");
        }
        return new { seconds };
    }
}
