using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;
using XuongKenh.Api.Jobs;

namespace XuongKenh.Tests;

/// <summary>Vòng đời việc nền: hủy, chạy lại, và OnEndedAsync ở các đường kết thúc không trọn.</summary>
public class JobBehaviorTests(JobTestFactory factory) : IClassFixture<JobTestFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private readonly HttpClient client = factory.CreateClient();

    [Fact]
    public async Task Loi_han_goi_OnEndedAsync_voi_Failed()
    {
        var queue = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope().ServiceProvider.GetRequiredService<JobQueue>();
        var job = await queue.EnqueueAsync(TrackingHandler.Type, new TrackingHandler.Params(Fail: true));

        var ended = await PollAsync(() => TrackingHandler.Ended.TryGetValue(job.Id, out var status) ? status : (JobStatus?)null, TimeSpan.FromSeconds(10));
        Assert.Equal(JobStatus.Failed, ended);
    }

    [Fact]
    public async Task Huy_viec_dang_chay_goi_OnEndedAsync_voi_Canceled()
    {
        var queue = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope().ServiceProvider.GetRequiredService<JobQueue>();
        var job = await queue.EnqueueAsync(TrackingHandler.Type, new TrackingHandler.Params(Fail: false));

        await PollAsync(async () => (await Get(job.Id)).Status == JobStatus.Running ? true : (bool?)null, TimeSpan.FromSeconds(10));
        var cancel = await client.PostAsync($"/api/jobs/{job.Id}/cancel", null);
        cancel.EnsureSuccessStatusCode();

        var status = await PollAsync(async () => (await Get(job.Id)).Status is JobStatus.Canceled ? JobStatus.Canceled : (JobStatus?)null, TimeSpan.FromSeconds(30));
        Assert.Equal(JobStatus.Canceled, status);
        var ended = await PollAsync(() => TrackingHandler.Ended.TryGetValue(job.Id, out var s) ? s : (JobStatus?)null, TimeSpan.FromSeconds(5));
        Assert.Equal(JobStatus.Canceled, ended);
    }

    [Fact]
    public async Task Huy_Echo_60_giay_roi_chay_lai_khong_bi_huy_ngay()
    {
        var created = await client.PostAsJsonAsync("/api/dev/echo", new EchoHandler.Params(3), Json);
        created.EnsureSuccessStatusCode();
        var job = (await created.Content.ReadFromJsonAsync<JobDto>(Json))!;

        var cancel = await client.PostAsync($"/api/jobs/{job.Id}/cancel", null);
        cancel.EnsureSuccessStatusCode();

        var canceled = await PollAsync(async () => (await Get(job.Id)).Status is JobStatus.Canceled ? JobStatus.Canceled : (JobStatus?)null, TimeSpan.FromSeconds(30));
        Assert.Equal(JobStatus.Canceled, canceled);

        var retry = await client.PostAsync($"/api/jobs/{job.Id}/retry", null);
        retry.EnsureSuccessStatusCode();

        var done = await PollAsync(async () => (await Get(job.Id)).Status is JobStatus.Done or JobStatus.Canceled ? (await Get(job.Id)).Status : (JobStatus?)null, TimeSpan.FromSeconds(15));
        Assert.Equal(JobStatus.Done, done);
    }

    private async Task<JobDto> Get(Guid id) => (await client.GetFromJsonAsync<JobDto>($"/api/jobs/{id}", Json))!;

    private static async Task<T?> PollAsync<T>(Func<T?> probe, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            var value = probe();
            if (value is not null) return value;
            await Task.Delay(TimeSpan.FromMilliseconds(300));
        }
        return default;
    }

    private static async Task<T?> PollAsync<T>(Func<Task<T?>> probe, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            var value = await probe();
            if (value is not null) return value;
            await Task.Delay(TimeSpan.FromMilliseconds(300));
        }
        return default;
    }
}
