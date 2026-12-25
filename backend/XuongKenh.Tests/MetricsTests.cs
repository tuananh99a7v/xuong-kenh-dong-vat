using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;

namespace XuongKenh.Tests;

/// <summary>Test với máy chủ giả cho videos.list/YouTube Analytics (docs/09 mục 1): không bao giờ gọi Google thật.</summary>
public class MetricsTests : IClassFixture<MetricsTestFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private readonly MetricsTestFactory factory;
    private readonly HttpClient client;

    public MetricsTests(MetricsTestFactory factory)
    {
        this.factory = factory;
        factory.Metrics.Stats.Clear();
        factory.Metrics.Channel.Clear();
        factory.Metrics.Retention.Clear();
        factory.Metrics.AnalyticsQuotaExceeded = false;
        client = factory.CreateClient();
    }

    private async Task<(Guid VideoId, AppDbContext Db)> SeedVideoWithYouTubePostAsync(string externalId, DateTimeOffset? publishedAt)
    {
        var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var now = clock.GetUtcNow();
        var channelId = await db.Channels.Select(x => x.Id).FirstAsync();

        var video = new Video { Id = Guid.CreateVersion7(now), ChannelId = channelId, Title = "Video số liệu", CreatedAt = now, UpdatedAt = now };
        db.Videos.Add(video);
        db.VideoPosts.Add(new VideoPost
        {
            VideoId = video.Id, Platform = Platform.YouTube, Url = $"https://www.youtube.com/shorts/{externalId}",
            ExternalId = externalId, PublishedAt = publishedAt,
        });
        await db.SaveChangesAsync();
        return (video.Id, db);
    }

    private async Task TriggerSyncAndWaitAsync()
    {
        await factory.SeedActiveAccountAsync();
        var response = await client.PostAsync("/api/metrics/sync", null);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var job = (await response.Content.ReadFromJsonAsync<JobDto>(Json))!;

        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        for (var i = 0; i < 200; i++)
        {
            var row = await db.Jobs.AsNoTracking().Where(x => x.Id == job.Id).Select(x => new { x.Status, x.Error }).FirstAsync();
            if (row.Status == JobStatus.Failed) throw new Exception($"SyncMetrics lỗi: {row.Error}");
            if (row.Status == JobStatus.Done) return;
            await Task.Delay(50);
        }
        throw new TimeoutException("SyncMetrics chưa xong kịp thời gian chờ");
    }

    [Fact]
    public async Task Analytics_tra_rong_thi_cac_cot_do_de_trong()
    {
        var (videoId, _) = await SeedVideoWithYouTubePostAsync("v-rong", DateTimeOffset.UtcNow.AddDays(-10));
        factory.Metrics.Stats["v-rong"] = new FakeYouTubeMetricsServer.VideoStat(1000, 50, 5, DateTimeOffset.UtcNow.AddDays(-10));
        // Cố ý không thêm "v-rong" vào Channel: Analytics coi như chưa có dòng nào cho video này.

        await TriggerSyncAndWaitAsync();

        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var snapshot = await db.MetricSnapshots.AsNoTracking().Where(x => x.VideoId == videoId).OrderByDescending(x => x.CapturedAt).FirstAsync();
        Assert.Equal(1000, snapshot.Views);
        Assert.Equal(50, snapshot.Likes);
        Assert.Null(snapshot.EngagedViews);
        Assert.Null(snapshot.AverageViewPercentage);
        Assert.Null(snapshot.AverageViewSeconds);
        Assert.Null(snapshot.NewFollowers);
        Assert.False(snapshot.IsManual);
    }

    [Fact]
    public async Task Het_luot_goi_Analytics_thi_moc_da_lay_tu_videosList_khong_mat()
    {
        var (videoId, _) = await SeedVideoWithYouTubePostAsync("v-quota", DateTimeOffset.UtcNow.AddDays(-10));
        factory.Metrics.Stats["v-quota"] = new FakeYouTubeMetricsServer.VideoStat(2000, 80, 10, DateTimeOffset.UtcNow.AddDays(-10));
        factory.Metrics.Channel["v-quota"] = new FakeYouTubeMetricsServer.AnalyticsRow(1800, 55.5, 12.3, 4, 9);
        factory.Metrics.AnalyticsQuotaExceeded = true;

        await TriggerSyncAndWaitAsync();

        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var snapshot = await db.MetricSnapshots.AsNoTracking().Where(x => x.VideoId == videoId).OrderByDescending(x => x.CapturedAt).FirstAsync();
        Assert.Equal(2000, snapshot.Views);
        Assert.Equal(80, snapshot.Likes);
        Assert.Null(snapshot.EngagedViews); // Analytics lỗi (403) nên cột riêng của nó để trống, không mất videos.list
        Assert.Null(snapshot.AverageViewPercentage);
    }

    [Fact]
    public async Task Chay_hai_lan_trong_ngay_khong_lam_sai_so_moi_nhat()
    {
        var (videoId, _) = await SeedVideoWithYouTubePostAsync("v-hailan", DateTimeOffset.UtcNow.AddDays(-5));
        factory.Metrics.Stats["v-hailan"] = new FakeYouTubeMetricsServer.VideoStat(100, 10, 1, DateTimeOffset.UtcNow.AddDays(-5));
        factory.Metrics.Channel["v-hailan"] = new FakeYouTubeMetricsServer.AnalyticsRow(90, 40, 8, 1, 2);
        await TriggerSyncAndWaitAsync();

        factory.Metrics.Stats["v-hailan"] = new FakeYouTubeMetricsServer.VideoStat(500, 30, 3, DateTimeOffset.UtcNow.AddDays(-5));
        factory.Metrics.Channel["v-hailan"] = new FakeYouTubeMetricsServer.AnalyticsRow(450, 60, 9, 2, 4);
        await TriggerSyncAndWaitAsync();

        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var post = await db.VideoPosts.AsNoTracking().FirstAsync(x => x.VideoId == videoId);
        Assert.Equal(500, post.Views);
        Assert.Equal(30, post.Likes);
        Assert.Equal(60, post.Retention);
        var snapshotCount = await db.MetricSnapshots.CountAsync(x => x.VideoId == videoId);
        Assert.Equal(2, snapshotCount);
    }

    [Fact]
    public async Task Nhap_tay_TikTok_tao_moc_va_gan_publishedAt_age_hours()
    {
        var videoDto = await CreateVideoAsync();
        var withTikTok = videoDto with
        {
            Posts = [new PostDto(Platform.TikTok, "https://www.tiktok.com/@kenh/video/123", null, null, null, null, null)],
        };
        var put = await client.PutAsJsonAsync($"/api/videos/{videoDto.Id}",
            new UpdateVideoRequest(withTikTok.Version, withTikTok.Title, withTikTok.Stage, withTikTok.PublishDate, withTikTok.Scenes,
                withTikTok.Caption, withTikTok.Tags, withTikTok.Facts, withTikTok.Sources, withTikTok.AiDraft, withTikTok.Credits,
                withTikTok.DoneChecks, withTikTok.Posts, withTikTok.SpeciesId, withTikTok.HookType, withTikTok.SeriesId, withTikTok.EpisodeNo), Json);
        put.EnsureSuccessStatusCode();
        var afterLink = (await put.Content.ReadFromJsonAsync<VideoDto>(Json))!;
        Assert.NotNull(afterLink.Posts.Single(p => p.Platform == Platform.TikTok).PublishedAt);

        var manual = await client.PostAsJsonAsync($"/api/videos/{videoDto.Id}/metrics",
            new ManualMetricRequest(Platform.TikTok, 1234, 45.5, 67, 8), Json);
        manual.EnsureSuccessStatusCode();

        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var snapshot = await db.MetricSnapshots.AsNoTracking().SingleAsync(x => x.VideoId == videoDto.Id);
        Assert.True(snapshot.IsManual);
        Assert.Equal(1234, snapshot.Views);
        Assert.Equal(67, snapshot.Likes);
        Assert.Equal(45.5, snapshot.AverageViewPercentage);
        Assert.Equal(8, snapshot.NewFollowers);
        Assert.NotNull(snapshot.AgeHours);
    }

    [Fact]
    public async Task Sua_tieu_de_khong_lam_mat_hookType()
    {
        var videoDto = await CreateVideoAsync();
        var withHook = new UpdateVideoRequest(videoDto.Version, videoDto.Title, videoDto.Stage, videoDto.PublishDate, videoDto.Scenes,
            videoDto.Caption, videoDto.Tags, videoDto.Facts, videoDto.Sources, videoDto.AiDraft, videoDto.Credits,
            videoDto.DoneChecks, videoDto.Posts, videoDto.SpeciesId, "con-so", videoDto.SeriesId, videoDto.EpisodeNo);
        var first = await client.PutAsJsonAsync($"/api/videos/{videoDto.Id}", withHook, Json);
        first.EnsureSuccessStatusCode();
        var afterHook = (await first.Content.ReadFromJsonAsync<VideoDto>(Json))!;
        Assert.Equal("con-so", afterHook.HookType);

        var renameOnly = new UpdateVideoRequest(afterHook.Version, "Tên mới", afterHook.Stage, afterHook.PublishDate, afterHook.Scenes,
            afterHook.Caption, afterHook.Tags, afterHook.Facts, afterHook.Sources, afterHook.AiDraft, afterHook.Credits,
            afterHook.DoneChecks, afterHook.Posts, afterHook.SpeciesId, afterHook.HookType, afterHook.SeriesId, afterHook.EpisodeNo);
        var second = await client.PutAsJsonAsync($"/api/videos/{videoDto.Id}", renameOnly, Json);
        second.EnsureSuccessStatusCode();
        var afterRename = (await second.Content.ReadFromJsonAsync<VideoDto>(Json))!;
        Assert.Equal("Tên mới", afterRename.Title);
        Assert.Equal("con-so", afterRename.HookType);
    }

    [Fact]
    public async Task Ranh_gioi_canh_khop_ban_da_dang_du_kich_ban_sua_sau()
    {
        var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var now = clock.GetUtcNow();
        var channelId = await db.Channels.Select(x => x.Id).FirstAsync();

        var scene1 = Guid.CreateVersion7(now);
        var scene2 = Guid.CreateVersion7(now);
        var scene3 = Guid.CreateVersion7(now);
        var publishedAt = now.AddDays(-1);

        var video = new Video
        {
            Id = Guid.CreateVersion7(now), ChannelId = channelId, Title = "Video có ranh giới cảnh", CreatedAt = now, UpdatedAt = now,
            Scenes = [new() { Id = scene1, Narration = "Một" }, new() { Id = scene2, Narration = "Hai" }, new() { Id = scene3, Narration = "Ba" }],
        };
        db.Videos.Add(video);

        var render = new Render
        {
            Id = Guid.CreateVersion7(now), VideoId = video.Id, Profile = RenderProfile.Final, CreatedAt = now.AddDays(-2),
            Scenes = [new(scene1, 30), new(scene2, 60), new(scene3, 30)],
        };
        db.Renders.Add(render);

        db.Publications.Add(new Publication
        {
            Id = Guid.CreateVersion7(now), VideoId = video.Id, Platform = Platform.YouTube, Mode = PublishMode.Now,
            Status = PublicationStatus.Published, RenderId = render.Id, ConfirmedAt = now, CreatedAt = now, UpdatedAt = now,
        });
        db.VideoPosts.Add(new VideoPost
        {
            VideoId = video.Id, Platform = Platform.YouTube, Url = "https://www.youtube.com/shorts/abc", ExternalId = "abc", PublishedAt = publishedAt,
        });
        await db.SaveChangesAsync();

        // Kịch bản sửa sau khi đã đăng: ranh giới phải vẫn theo bản Render cũ, không theo cảnh mới này.
        video.Scenes = [new() { Id = Guid.CreateVersion7(now), Narration = "Cảnh mới hoàn toàn" }];
        await db.SaveChangesAsync();

        var metrics = await client.GetFromJsonAsync<List<PlatformMetricsDto>>($"/api/videos/{video.Id}/metrics", Json);
        var youTube = metrics!.Single(x => x.Platform == Platform.YouTube);
        Assert.Equal(3, youTube.SceneBoundaries.Count);
        Assert.Equal(scene1, youTube.SceneBoundaries[0].SceneId);
        Assert.Equal(0, youTube.SceneBoundaries[0].Start);
        Assert.Equal(0.25, youTube.SceneBoundaries[0].End, precision: 6);
        Assert.Equal(scene2, youTube.SceneBoundaries[1].SceneId);
        Assert.Equal(0.25, youTube.SceneBoundaries[1].Start, precision: 6);
        Assert.Equal(0.75, youTube.SceneBoundaries[1].End, precision: 6);
        Assert.Equal(scene3, youTube.SceneBoundaries[2].SceneId);
        Assert.Equal(0.75, youTube.SceneBoundaries[2].Start, precision: 6);
        Assert.Equal(1, youTube.SceneBoundaries[2].End, precision: 6);
    }

    private async Task<VideoDto> CreateVideoAsync()
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var channelId = await db.Channels.Select(x => x.Id).FirstAsync();
        var response = await client.PostAsJsonAsync("/api/videos", new CreateVideoRequest(channelId, null), Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<VideoDto>(Json))!;
    }
}
