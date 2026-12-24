using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Jobs;

namespace XuongKenh.Tests;

/// <summary>"TestClaim" không có bộ xử lý đăng ký nên JobWorker thật đang chạy trong ApiFactory không đụng tới các việc này.</summary>
public class JobQueueTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string TestType = "TestClaim";

    [Fact]
    public async Task Bon_worker_cung_lay_200_viec_khong_trung_khong_sot()
    {
        var scopeFactory = factory.Services.GetRequiredService<IServiceScopeFactory>();

        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var queue = scope.ServiceProvider.GetRequiredService<JobQueue>();
            for (var i = 0; i < 200; i++) await queue.EnqueueAsync(TestType, new { });
        }

        var claimed = new ConcurrentBag<Guid>();
        var workers = Enumerable.Range(0, 4).Select(async worker =>
        {
            for (; ; )
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var queue = scope.ServiceProvider.GetRequiredService<JobQueue>();
                var job = await queue.ClaimAsync([TestType], $"worker-{worker}", CancellationToken.None);
                if (job is null) break;
                claimed.Add(job.Id);
            }
        });
        await Task.WhenAll(workers);

        Assert.Equal(200, claimed.Count);
        Assert.Equal(200, claimed.Distinct().Count());
    }

    [Fact]
    public async Task Viec_qua_han_khoa_duoc_lay_lai_het_luot_thi_Failed()
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var queue = scope.ServiceProvider.GetRequiredService<JobQueue>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var job = await queue.EnqueueAsync(TestType, new { }, maxAttempts: 2);
        var first = await queue.ClaimAsync([TestType], "w1", CancellationToken.None);
        Assert.NotNull(first);
        Assert.Equal(1, first!.Attempts);

        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE jobs SET locked_until = now() - interval '1 second' WHERE id = {job.Id}");

        var second = await queue.ClaimAsync([TestType], "w2", CancellationToken.None);
        Assert.NotNull(second);
        Assert.Equal(2, second!.Attempts);

        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE jobs SET locked_until = now() - interval '1 second' WHERE id = {job.Id}");
        var reaped = await queue.ReapDeadAsync(CancellationToken.None);
        var ours = Assert.Single(reaped.Where(x => x.Id == job.Id));
        Assert.Equal(JobStatus.Failed, ours.Status);
    }

    [Fact]
    public async Task Loi_tam_thoi_xep_lai_cho_lau_hon_loi_thuong_dung_han()
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var queue = scope.ServiceProvider.GetRequiredService<JobQueue>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var retryJob = await queue.EnqueueAsync(TestType, new { }, maxAttempts: 3);
        var claimed = await queue.ClaimAsync([TestType], "w1", CancellationToken.None);
        var status = await queue.FailAsync(claimed!.Id, "w1", retry: true, "tạm thời", CancellationToken.None);
        Assert.Equal(JobStatus.Queued, status);
        var reloaded = await db.Jobs.AsNoTracking().FirstAsync(x => x.Id == retryJob.Id);
        Assert.True(reloaded.RunAt > DateTimeOffset.UtcNow.AddSeconds(10), "lỗi tạm thời phải chờ lâu hơn mới chạy lại");

        var hardJob = await queue.EnqueueAsync(TestType, new { }, maxAttempts: 3);
        var claimedHard = await queue.ClaimAsync([TestType], "w1", CancellationToken.None);
        var hardStatus = await queue.FailAsync(claimedHard!.Id, "w1", retry: false, "lỗi hẳn", CancellationToken.None);
        Assert.Equal(JobStatus.Failed, hardStatus);
    }

    [Fact]
    public void NextRun_tinh_dung_03_30_gio_Viet_Nam_va_tu_nhay_sang_mai_khi_da_qua()
    {
        // 02:00 UTC = 09:00 giờ Việt Nam, 03:30 hôm đó đã qua nên lần chạy kế tiếp là 03:30 hôm sau.
        var afterToday = new DateTimeOffset(2026, 1, 5, 2, 0, 0, TimeSpan.Zero);
        var next = RecurringScheduler.NextRun(new TimeOnly(3, 30), afterToday);
        var local = TimeZoneInfo.ConvertTime(next, RecurringScheduler.Zone).DateTime;
        Assert.Equal(new DateTime(2026, 1, 6, 3, 30, 0), local);

        // 19:00 UTC ngày 5/1 = 02:00 giờ Việt Nam ngày 6/1, 03:30 chưa tới nên lần chạy là cùng ngày hôm đó.
        var beforeToday = new DateTimeOffset(2026, 1, 5, 19, 0, 0, TimeSpan.Zero);
        var next2 = RecurringScheduler.NextRun(new TimeOnly(3, 30), beforeToday);
        var local2 = TimeZoneInfo.ConvertTime(next2, RecurringScheduler.Zone).DateTime;
        Assert.Equal(new DateTime(2026, 1, 6, 3, 30, 0), local2);
        Assert.True(next2 > beforeToday);
    }
}
