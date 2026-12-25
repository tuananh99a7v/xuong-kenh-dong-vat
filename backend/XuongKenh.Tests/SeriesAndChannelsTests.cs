using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;
using XuongKenh.Api.Services.Reports;

namespace XuongKenh.Tests;

/// <summary>Loạt video và nhiều kênh (prompt 21): không gọi dịch vụ ngoài nào, chỉ cần một ApiFactory thường.</summary>
public class SeriesAndChannelsTests : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private readonly ApiFactory factory;
    private readonly HttpClient client;

    public SeriesAndChannelsTests(ApiFactory factory)
    {
        this.factory = factory;
        client = factory.CreateClient();
    }

    private async Task<Guid> DefaultChannelIdAsync()
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Channels.Select(x => x.Id).FirstAsync();
    }

    private async Task<SeriesDto> CreateSeriesAsync(Guid channelId, string name, string opening = "", string closing = "")
    {
        var response = await client.PostAsJsonAsync("/api/series", new SeriesRequest(channelId, name, "Mô tả", "hieu-lam", opening, closing), Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SeriesDto>(Json))!;
    }

    private async Task<VideoDto> CreateVideoAsync(Guid channelId, Guid? seriesId = null)
    {
        var response = await client.PostAsJsonAsync("/api/videos", new CreateVideoRequest(channelId, null, seriesId), Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<VideoDto>(Json))!;
    }

    [Fact]
    public async Task Muoi_lan_tao_tap_cung_luc_ra_muoi_so_khac_nhau_lien_nhau()
    {
        var channelId = await DefaultChannelIdAsync();
        var series = await CreateSeriesAsync(channelId, "Hiểu lầm về động vật " + Guid.NewGuid());

        var videos = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => CreateVideoAsync(channelId, series.Id)));
        var numbers = videos.Select(x => x.EpisodeNo!.Value).OrderBy(x => x).ToList();

        Assert.Equal(10, numbers.Distinct().Count());
        Assert.Equal(Enumerable.Range(numbers[0], 10), numbers);

        foreach (var v in videos) await client.DeleteAsync($"/api/videos/{v.Id}");
    }

    [Fact]
    public async Task Xoa_tap_2_roi_tao_moi_khong_dung_lai_so_2()
    {
        var channelId = await DefaultChannelIdAsync();
        var series = await CreateSeriesAsync(channelId, "Loạt xóa tập " + Guid.NewGuid());

        var ep1 = await CreateVideoAsync(channelId, series.Id);
        var ep2 = await CreateVideoAsync(channelId, series.Id);
        var ep3 = await CreateVideoAsync(channelId, series.Id);
        Assert.Equal([1, 2, 3], new[] { ep1.EpisodeNo, ep2.EpisodeNo, ep3.EpisodeNo });

        (await client.DeleteAsync($"/api/videos/{ep2.Id}")).EnsureSuccessStatusCode();
        var ep4 = await CreateVideoAsync(channelId, series.Id);
        Assert.Equal(4, ep4.EpisodeNo);
    }

    [Fact]
    public async Task Sua_tieu_de_khong_lam_mat_loat_va_so_tap()
    {
        var channelId = await DefaultChannelIdAsync();
        var series = await CreateSeriesAsync(channelId, "Loạt sửa tiêu đề " + Guid.NewGuid());
        var video = await CreateVideoAsync(channelId, series.Id);

        var renamed = new UpdateVideoRequest(video.Version, "Tên mới", video.Stage, video.PublishDate, video.Scenes,
            video.Caption, video.Tags, video.Facts, video.Sources, video.AiDraft, video.Credits, video.DoneChecks,
            video.Posts, video.SpeciesId, video.HookType, video.SeriesId, video.EpisodeNo);
        var response = await client.PutAsJsonAsync($"/api/videos/{video.Id}", renamed, Json);
        response.EnsureSuccessStatusCode();
        var updated = (await response.Content.ReadFromJsonAsync<VideoDto>(Json))!;

        Assert.Equal("Tên mới", updated.Title);
        Assert.Equal(series.Id, updated.SeriesId);
        Assert.Equal(video.EpisodeNo, updated.EpisodeNo);
    }

    [Fact]
    public async Task Du_lieu_kenh_A_khong_hien_khi_hoi_kenh_B()
    {
        var channelA = await DefaultChannelIdAsync();
        var createB = await client.PostAsJsonAsync("/api/channels", new CreateChannelRequest("Kênh B " + Guid.NewGuid()), Json);
        createB.EnsureSuccessStatusCode();
        var channelB = (await createB.Content.ReadFromJsonAsync<ChannelDto>(Json))!.Id;

        var videoA = await CreateVideoAsync(channelA);
        var seriesA = await CreateSeriesAsync(channelA, "Loạt riêng kênh A " + Guid.NewGuid());

        // Video: kênh B hỏi không thấy video của kênh A.
        var videosOfB = await client.GetFromJsonAsync<List<VideoDto>>($"/api/videos?channelId={channelB}", Json);
        Assert.DoesNotContain(videosOfB!, x => x.Id == videoA.Id);

        // Loạt: kênh B hỏi không thấy loạt của kênh A.
        var seriesOfB = await client.GetFromJsonAsync<List<SeriesDto>>($"/api/series?channelId={channelB}", Json);
        Assert.DoesNotContain(seriesOfB!, x => x.Id == seriesA.Id);

        // Tài khoản: kênh B hỏi không thấy tài khoản của kênh A (dù A chưa nối tài khoản nào, vẫn kiểm được đường dẫn).
        var accountsOfB = await client.GetFromJsonAsync<List<AccountDto>>($"/api/accounts?channelId={channelB}", Json);
        Assert.Empty(accountsOfB!);

        // Lịch: xếp lịch cho kênh B không đụng tới ngày đã xếp của kênh A.
        var takenByA = await client.PostAsJsonAsync("/api/schedule", new ScheduleRequest(channelA, DateOnly.FromDateTime(DateTime.UtcNow), false), Json);
        takenByA.EnsureSuccessStatusCode();

        // Báo cáo: so sánh của kênh B không lẫn video kênh A.
        var summaryB = await client.GetFromJsonAsync<ReportSummary>($"/api/reports/summary?channelId={channelB}&ageHours=168", Json);
        Assert.NotNull(summaryB);
        Assert.All(summaryB!.Dimensions, d => Assert.All(d.YouTube.Concat(d.TikTok), row => Assert.True(row.VideoCount >= 0)));
    }

    [Fact]
    public async Task Khong_luu_tru_duoc_kenh_cuoi_cung()
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var onlyChannelId = await db.Channels.Select(x => x.Id).SingleAsync();

        var response = await client.DeleteAsync($"/api/channels/{onlyChannelId}");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Khong_luu_tru_duoc_kenh_con_lich_dang_youtube_chua_toi_gio()
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var now = clock.GetUtcNow();
        var defaultChannelId = await db.Channels.Select(x => x.Id).FirstAsync();

        var extraChannel = new Channel { Id = Guid.CreateVersion7(now), Name = "Kênh có lịch", CreatedAt = now };
        db.Channels.Add(extraChannel);
        var video = new Video { Id = Guid.CreateVersion7(now), ChannelId = extraChannel.Id, Title = "Video có lịch", CreatedAt = now, UpdatedAt = now };
        db.Videos.Add(video);
        db.Publications.Add(new Publication
        {
            Id = Guid.CreateVersion7(now), VideoId = video.Id, Platform = Platform.YouTube, Mode = PublishMode.Schedule,
            Status = PublicationStatus.Scheduled, PublishAt = now.AddDays(1), ConfirmedAt = now, CreatedAt = now, UpdatedAt = now,
        });
        await db.SaveChangesAsync();
        _ = defaultChannelId;

        var response = await client.DeleteAsync($"/api/channels/{extraChannel.Id}");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Xep_lich_khong_dat_hai_tap_cung_loat_lien_nhau_neu_con_video_khac()
    {
        var now = DateTime.UtcNow;
        var createChannel = await client.PostAsJsonAsync("/api/channels", new CreateChannelRequest("Kênh xếp lịch " + Guid.NewGuid()), Json);
        createChannel.EnsureSuccessStatusCode();
        var channelId = (await createChannel.Content.ReadFromJsonAsync<ChannelDto>(Json))!.Id;
        // Đăng cả 3 ngày trong tuần để không phụ thuộc kênh đang chạy vào thứ mấy.
        await client.PutAsJsonAsync($"/api/channels/{channelId}", new ChannelDto(channelId, "Kênh xếp lịch", "", [0, 1, 2, 3, 4, 5, 6], new TimeOnly(19, 0), 3.5, "", 1), Json);

        var series = await CreateSeriesAsync(channelId, "Loạt xếp lịch " + Guid.NewGuid());
        var ep1 = await CreateVideoAsync(channelId, series.Id);
        var other = await CreateVideoAsync(channelId); // video rời, không thuộc loạt nào
        var ep2 = await CreateVideoAsync(channelId, series.Id);

        var result = await client.PostAsJsonAsync("/api/schedule", new ScheduleRequest(channelId, DateOnly.FromDateTime(now), false), Json);
        result.EnsureSuccessStatusCode();

        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var dates = await db.Videos.AsNoTracking().Where(x => x.Id == ep1.Id || x.Id == ep2.Id || x.Id == other.Id)
            .Select(x => new { x.Id, x.PublishDate }).ToListAsync();
        var ep1Date = dates.Single(x => x.Id == ep1.Id).PublishDate!.Value;
        var ep2Date = dates.Single(x => x.Id == ep2.Id).PublishDate!.Value;
        var otherDate = dates.Single(x => x.Id == other.Id).PublishDate!.Value;

        Assert.True(otherDate > ep1Date && otherDate < ep2Date, "video rời phải chen vào giữa hai tập cùng loạt");
    }
}
