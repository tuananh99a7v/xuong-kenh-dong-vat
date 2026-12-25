using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;
using XuongKenh.Api.Jobs;
using XuongKenh.Api.Services.Reports;

namespace XuongKenh.Tests;

/// <summary>Báo cáo tuần (prompt 20): không gọi Claude/YouTube thật, dùng đồng hồ giả của AiTestFactory để
/// điều khiển "hôm nay" cho WeeklyReportHandler và tuổi video cho ReportService.</summary>
public class ReportsTests : IClassFixture<AiTestFactory>
{
    private readonly AiTestFactory factory;
    private readonly HttpClient client;

    public ReportsTests(AiTestFactory factory)
    {
        this.factory = factory;
        client = factory.CreateClient();
    }

    private async Task<Guid> SeedVideoAsync(AppDbContext db, Guid channelId, DateTimeOffset now, string group,
        Platform platform, DateTimeOffset publishedAt, long? views, int ageHoursOffset = 0)
    {
        var video = new Video { Id = Guid.CreateVersion7(now), ChannelId = channelId, Title = $"Video {Guid.NewGuid():N}",
            Group = group, CreatedAt = now, UpdatedAt = now };
        db.Videos.Add(video);
        db.VideoPosts.Add(new VideoPost { VideoId = video.Id, Platform = platform, Url = "https://example.test/x", PublishedAt = publishedAt });
        if (views is not null || ageHoursOffset == 0)
        {
            var ageHours = (int)(now - publishedAt).TotalHours + ageHoursOffset;
            db.MetricSnapshots.Add(new MetricSnapshot
            {
                VideoId = video.Id, Platform = platform, CapturedAt = now, AgeHours = ageHours, Views = views, IsManual = false,
            });
        }
        await db.SaveChangesAsync();
        return video.Id;
    }

    private static ReportGroupRow? GroupRow(ReportSummary summary, string dimension, string key) =>
        summary.Dimensions.Single(x => x.Dimension == dimension).YouTube.SingleOrDefault(x => x.GroupKey == key);

    [Fact]
    public async Task Video_moi_dang_mot_ngay_khong_lot_vao_ban_so_bay_ngay()
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var reports = scope.ServiceProvider.GetRequiredService<ReportService>();
        var channelId = await db.Channels.Select(x => x.Id).FirstAsync();
        var now = DateTimeOffset.UtcNow;

        var recentId = await SeedVideoAsync(db, channelId, now, "nhom-rieng-moi", Platform.YouTube, now.AddHours(-24), 999);

        var summary = await reports.SummaryAsync(channelId, 168, CancellationToken.None);
        Assert.Null(GroupRow(summary, "group", "nhom-rieng-moi"));
        _ = recentId;
    }

    [Fact]
    public async Task Mot_video_mot_trieu_luot_xem_khong_lam_nhom_dung_dau_neu_con_lai_thap()
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var reports = scope.ServiceProvider.GetRequiredService<ReportService>();
        var channelId = await db.Channels.Select(x => x.Id).FirstAsync();
        var now = DateTimeOffset.UtcNow;
        var publishedAt = now.AddHours(-168);
        const string outlierGroup = "nhom-noi-bat";
        const string steadyGroup = "nhom-deu-cao";

        foreach (var views in new long[] { 100, 100, 100, 100, 100 })
            await SeedVideoAsync(db, channelId, now, outlierGroup, Platform.YouTube, publishedAt, views);
        await SeedVideoAsync(db, channelId, now, outlierGroup, Platform.YouTube, publishedAt, 1_000_000);

        foreach (var views in new long[] { 5000, 5000, 5000, 5000, 5000 })
            await SeedVideoAsync(db, channelId, now, steadyGroup, Platform.YouTube, publishedAt, views);

        var summary = await reports.SummaryAsync(channelId, 168, CancellationToken.None);
        var outlierRow = GroupRow(summary, "group", outlierGroup)!;
        var steadyRow = GroupRow(summary, "group", steadyGroup)!;

        Assert.Equal(100, outlierRow.MedianViews);
        Assert.Equal(5000, steadyRow.MedianViews);
        Assert.True(steadyRow.MedianViews > outlierRow.MedianViews, "trung vị không được để một video nổi bật kéo cả nhóm lên");
    }

    [Fact]
    public async Task Nhom_duoi_5_video_khong_duoc_xep_hang()
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var reports = scope.ServiceProvider.GetRequiredService<ReportService>();
        var channelId = await db.Channels.Select(x => x.Id).FirstAsync();
        var now = DateTimeOffset.UtcNow;
        var publishedAt = now.AddHours(-168);
        const string smallGroup = "nhom-bon-video";

        foreach (var views in new long[] { 10, 20, 30, 40 })
            await SeedVideoAsync(db, channelId, now, smallGroup, Platform.YouTube, publishedAt, views);

        var summary = await reports.SummaryAsync(channelId, 168, CancellationToken.None);
        var row = GroupRow(summary, "group", smallGroup)!;
        Assert.Equal(4, row.VideoCount);
        Assert.False(row.Ranked);
    }

    [Fact]
    public async Task Video_chua_biet_luot_xem_khong_tinh_thanh_0_lam_lech_trung_vi()
    {
        // Hồi quy: MetricsWriter không bao giờ ghi 0 thay cho trống (nhập tay bỏ trống "Lượt xem", hay
        // YouTube không trả viewCount) — ReportService trước đây coi trống là 0, kéo trung vị xuống sai.
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var reports = scope.ServiceProvider.GetRequiredService<ReportService>();
        var channelId = await db.Channels.Select(x => x.Id).FirstAsync();
        var now = DateTimeOffset.UtcNow;
        var publishedAt = now.AddHours(-168);
        const string group = "nhom-thieu-so-lieu";

        foreach (var views in new long[] { 200, 300, 400 })
            await SeedVideoAsync(db, channelId, now, group, Platform.YouTube, publishedAt, views);
        await SeedVideoAsync(db, channelId, now, group, Platform.YouTube, publishedAt, views: null);

        var summary = await reports.SummaryAsync(channelId, 168, CancellationToken.None);
        var row = GroupRow(summary, "group", group)!;
        Assert.Equal(3, row.VideoCount); // video chưa biết lượt xem không được tính, không phải tính là 0
        Assert.Equal(300, row.MedianViews);
    }

    [Fact]
    public async Task GET_summary_qua_HTTP_tra_dung_hinh_dang()
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var channelId = await db.Channels.Select(x => x.Id).FirstAsync();

        var response = await client.GetFromJsonAsync<ReportSummary>($"/api/reports/summary?channelId={channelId}&ageHours=168");
        Assert.NotNull(response);
        Assert.Equal(168, response!.AgeHours);
        Assert.Equal(5, response.Dimensions.Count);
    }

    private async Task RunWeeklyReportAsync(AiTestFactory f, DateTimeOffset simulatedNow)
    {
        f.Clock.SetUtcNow(simulatedNow);
        await using var scope = f.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<WeeklyReportHandler>();
        await handler.RunAsync(new JobContext(Guid.NewGuid(), null, "{}"), CancellationToken.None);
    }

    [Fact]
    public async Task Chay_viec_hai_lan_trong_tuan_chi_co_mot_bao_cao_ngay_ca_khi_lan_dau_vao_thu_ba()
    {
        var local = new AiTestFactory();
        await local.InitializeAsync();
        try
        {
            await using var scope = local.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var channelId = await db.Channels.Select(x => x.Id).FirstAsync();

            // Giả định "hôm nay" là một thứ Ba (2026-12-29 là thứ Ba) — việc nền chạy lần đầu không đúng
            // thứ Hai vẫn phải tạo được báo cáo của tuần trước (tự kiểm mục 3).
            var tuesday = new DateTimeOffset(2026, 12, 29, 7, 0, 0, TimeSpan.Zero);
            await RunWeeklyReportAsync(local, tuesday);

            var afterFirst = await db.WeeklyReports.AsNoTracking().Where(x => x.ChannelId == channelId).ToListAsync();
            Assert.Single(afterFirst);

            // Chạy lại trong cùng tuần (một ngày khác) không tạo thêm báo cáo thứ hai.
            await RunWeeklyReportAsync(local, tuesday.AddDays(1));
            var afterSecond = await db.WeeklyReports.AsNoTracking().Where(x => x.ChannelId == channelId).ToListAsync();
            Assert.Single(afterSecond);
            Assert.Equal(afterFirst[0].Id, afterSecond[0].Id);
        }
        finally
        {
            await ((IAsyncLifetime)local).DisposeAsync();
        }
    }

    [Fact]
    public async Task Tuan_khong_co_video_nao_van_ra_bao_cao_de_doc()
    {
        var local = new AiTestFactory();
        await local.InitializeAsync();
        try
        {
            await using var scope = local.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var channelId = await db.Channels.Select(x => x.Id).FirstAsync();

            await RunWeeklyReportAsync(local, new DateTimeOffset(2026, 12, 29, 7, 0, 0, TimeSpan.Zero));

            var report = await db.WeeklyReports.AsNoTracking().SingleAsync(x => x.ChannelId == channelId);
            var numbers = WeeklyNumbers.Parse(report.Numbers);
            Assert.Equal(0, numbers.VideosPublished);
            Assert.Null(numbers.BestVideo);
            Assert.Null(numbers.WorstVideo);
            Assert.Null(numbers.WorstDrop);
        }
        finally
        {
            await ((IAsyncLifetime)local).DisposeAsync();
        }
    }
}
