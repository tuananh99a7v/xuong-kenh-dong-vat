using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;
using XuongKenh.Api.Jobs;
using XuongKenh.Api.Services.Media;
using XuongKenh.Api.Services.Render;

namespace XuongKenh.Tests;

/// <summary>Test với máy chủ YouTube giả (docs/09 mục 1): không bao giờ gọi Google/YouTube thật.</summary>
public class PublicationsTests : IClassFixture<PublicationsTestFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private readonly PublicationsTestFactory factory;
    private readonly HttpClient client;

    public PublicationsTests(PublicationsTestFactory factory)
    {
        this.factory = factory;
        factory.YouTube.Reset(); // mỗi test một trạng thái sạch, dù dùng chung một máy chủ giả cho cả lớp
        client = factory.CreateClient();
    }

    private async Task<(Guid VideoId, Guid RenderId)> SeedPublishableVideoAsync(byte[] fileBytes)
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var store = scope.ServiceProvider.GetRequiredService<IMediaStore>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var now = clock.GetUtcNow();
        var channelId = await db.Channels.Select(x => x.Id).FirstAsync();

        var video = new Video
        {
            Id = Guid.CreateVersion7(now), ChannelId = channelId, Title = "Video thử đăng", Stage = VideoStage.Ready,
            DoneChecks = [.. Catalog.PrePublishChecks], CreatedAt = now, UpdatedAt = now,
        };
        db.Videos.Add(video);
        await db.SaveChangesAsync();

        var settings = await EditState.EnsureSettingsAsync(db, video.Id, CancellationToken.None);
        var plan = await RenderInputBuilder.BuildAsync(db, video, settings, RenderProfile.Final, CancellationToken.None);
        var hash = RenderInputBuilder.Hash(plan.Inputs);

        var assetId = Guid.CreateVersion7(now);
        var relative = store.RelativePath(assetId, "", "mp4");
        var fullPath = store.Resolve(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await File.WriteAllBytesAsync(fullPath, fileBytes);

        db.MediaAssets.Add(new MediaAsset
        {
            Id = assetId, Kind = MediaKind.Render, Origin = MediaOrigin.Render, Status = MediaStatus.Ready, Title = "Bản cuối",
            FilePath = relative, ContentType = "video/mp4", Bytes = fileBytes.Length, CreatedAt = now,
        });
        var render = new Render { Id = Guid.CreateVersion7(now), VideoId = video.Id, Profile = RenderProfile.Final, AssetId = assetId, InputHash = hash, CreatedAt = now };
        db.Renders.Add(render);
        await db.SaveChangesAsync();

        return (video.Id, render.Id);
    }

    private static byte[] FakeFile(int bytes) => [.. Enumerable.Range(0, bytes).Select(i => (byte)(i % 251))];

    private object PublishBody(Guid renderId, PublishMode mode, DateTimeOffset? publishAt = null) => new
    {
        platform = "youTube", mode = mode.ToString(), renderId, title = "Tiêu đề thử", description = "Mô tả thử",
        tags = new[] { "dong-vat" }, publishAt, madeForKids = false, syntheticMedia = false, paidPromotion = false,
    };

    [Fact]
    public async Task Tai_tron_mot_lan_khong_dut_quang()
    {
        await factory.SeedActiveAccountAsync();
        var (videoId, renderId) = await SeedPublishableVideoAsync(FakeFile(700_000));

        var response = await client.PostAsJsonAsync($"/api/videos/{videoId}/publications", PublishBody(renderId, PublishMode.Now), Json);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var publicationId = (await response.Content.ReadFromJsonAsync<PublicationDto>(Json))!.Id;
        var pub = await WaitForStatusAsync(publicationId, PublicationStatus.Processing, PublicationStatus.Published);
        Assert.Equal(1, factory.YouTube.CreateSessionCalls);
        Assert.True(factory.YouTube.ChunkCalls >= 3); // 700_000 byte / 256 KiB ⇒ ít nhất 3 đoạn
        Assert.NotNull(factory.YouTube.CreatedVideoId);
        Assert.Equal(PublicationStatus.Processing, pub.Status);
    }

    [Fact]
    public async Task Dut_giua_chung_roi_tai_tiep_dung_byte_khong_tao_video_thu_hai()
    {
        await factory.SeedActiveAccountAsync();
        var (videoId, renderId) = await SeedPublishableVideoAsync(FakeFile(700_000));

        // Đoạn thứ 2 trên 3 giả vờ mất mạng giữa chừng; job nền tự xếp lại và gửi tiếp, không đoán giờ.
        factory.YouTube.FailOnChunkNumber = 2;

        var response = await client.PostAsJsonAsync($"/api/videos/{videoId}/publications", PublishBody(renderId, PublishMode.Now), Json);
        var publicationId = (await response.Content.ReadFromJsonAsync<PublicationDto>(Json))!.Id;

        // Việc nền tự lùi 30 giây trước khi thử lại (JobQueue.FailAsync); nhảy thẳng qua chờ đó cho test
        // nhanh, chỉ sau khi chắc chắn đoạn gây lỗi đã thật sự chạy tới (ChunkCalls đã tăng).
        await WaitForConditionAsync(() => factory.YouTube.ChunkCalls >= 2);
        await SkipRetryBackoffAsync(videoId);

        var pub = await WaitForStatusAsync(publicationId, PublicationStatus.Processing, PublicationStatus.Published);
        Assert.Equal(1, factory.YouTube.CreateSessionCalls); // không tạo phiên mới, chỉ gửi tiếp
        Assert.NotNull(factory.YouTube.CreatedVideoId); // đúng một video được tạo
        Assert.Equal(PublicationStatus.Processing, pub.Status);
    }

    [Fact]
    public async Task Hai_lan_bam_cung_luc_chi_mot_lan_dang()
    {
        await factory.SeedActiveAccountAsync();
        var (videoId, renderId) = await SeedPublishableVideoAsync(FakeFile(10_000));

        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
            client.PostAsJsonAsync($"/api/videos/{videoId}/publications", PublishBody(renderId, PublishMode.Now), Json)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Accepted);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);

        // Chờ việc nền của lần đăng thành công chạy xong hẳn — máy chủ giả và JobWorker dùng chung cho cả
        // lớp test (IClassFixture), việc còn dở sẽ lọt sang làm sai số đếm của test chạy sau.
        var accepted = responses.First(r => r.StatusCode == HttpStatusCode.Accepted);
        var publicationId = (await accepted.Content.ReadFromJsonAsync<PublicationDto>(Json))!.Id;
        await WaitForStatusAsync(publicationId, PublicationStatus.Processing, PublicationStatus.Published);
    }

    /// <summary>docs/14 mục 4: schedule luôn gửi private + publishAt; now gửi public. Không đường nào
    /// bỏ trống privacyStatus (docs/07 mục 1: thiếu trường này YouTube tự coi là công khai).</summary>
    [Theory]
    [InlineData(PublishMode.Now, "public")]
    [InlineData(PublishMode.Schedule, "private")]
    public async Task Gui_dung_privacyStatus_theo_che_do_dang(PublishMode mode, string expectedPrivacyStatus)
    {
        await factory.SeedActiveAccountAsync();
        var (videoId, renderId) = await SeedPublishableVideoAsync(FakeFile(1000));
        string? sessionBody = null;
        factory.YouTube.Respond = req =>
        {
            // Đọc thân yêu cầu ngay lúc này: HttpClient có thể giải phóng Content sau khi gửi xong, đọc
            // trễ hơn (ở ngoài assertion) sẽ gặp ObjectDisposedException.
            if (req.Method == HttpMethod.Post) sessionBody = req.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            return factory.YouTube.HandleDefault(req);
        };

        var publishAt = mode == PublishMode.Schedule ? DateTimeOffset.UtcNow.AddHours(1) : (DateTimeOffset?)null;
        var response = await client.PostAsJsonAsync($"/api/videos/{videoId}/publications", PublishBody(renderId, mode, publishAt), Json);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        await WaitForStatusAsync((await response.Content.ReadFromJsonAsync<PublicationDto>(Json))!.Id,
            PublicationStatus.Processing, PublicationStatus.Scheduled, PublicationStatus.Published);

        Assert.NotNull(sessionBody);
        Assert.Contains("\"privacyStatus\":\"" + expectedPrivacyStatus + "\"", sessionBody, StringComparison.Ordinal);
        if (mode == PublishMode.Schedule) Assert.Contains("\"publishAt\"", sessionBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nguoi_phu_bi_tu_choi_va_khong_chay_lai_duoc_qua_duong_jobs()
    {
        var editor = await factory.CreateClientAsAsync("bien-tap-pub", "MatKhauBienTapRatDai123", UserRole.Editor);
        var ownerClient = factory.CreateClient();
        var (videoId, renderId) = await SeedPublishableVideoAsync(FakeFile(1000));
        await factory.SeedActiveAccountAsync();

        var asEditor = await editor.PostAsJsonAsync($"/api/videos/{videoId}/publications", PublishBody(renderId, PublishMode.Now), Json);
        Assert.Equal(HttpStatusCode.Forbidden, asEditor.StatusCode);

        var asOwner = await ownerClient.PostAsJsonAsync($"/api/videos/{videoId}/publications", PublishBody(renderId, PublishMode.Now), Json);
        var publicationId = (await asOwner.Content.ReadFromJsonAsync<PublicationDto>(Json))!.Id;

        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = await WaitForJobAsync(db, videoId);
        var retry = await ownerClient.PostAsync($"/api/jobs/{job.Id}/retry", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, retry.StatusCode);
        var cancel = await ownerClient.PostAsync($"/api/jobs/{job.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, cancel.StatusCode);
    }

    /// <summary>prompt 16 mục 7: video có loài thì mục "loai" tự tính theo clip đã xác nhận, không tin
    /// doneChecks cho mục này nữa — không thì tự đăng được dù còn clip chưa xác nhận đúng loài.</summary>
    [Fact]
    public async Task Video_co_loai_con_clip_chua_xac_nhan_dung_loai_thi_khong_dang_duoc()
    {
        await factory.SeedActiveAccountAsync();
        var (videoId, renderId) = await SeedPublishableVideoAsync(FakeFile(1000));

        await using (var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var video = await db.Videos.FirstAsync(x => x.Id == videoId);
            video.SpeciesId = Guid.CreateVersion7();
            db.Species.Add(new XuongKenh.Api.Domain.Species
            {
                Id = video.SpeciesId.Value, ViName = "Loài thử", EnglishName = "", ScientificName = "Testus publicationis",
                CreatedAt = DateTimeOffset.UtcNow,
            });
            var clipAssetId = Guid.CreateVersion7();
            db.MediaAssets.Add(new MediaAsset
            {
                Id = clipAssetId, Kind = MediaKind.Video, Origin = MediaOrigin.Upload, Status = MediaStatus.Ready, Title = "clip",
                FilePath = "cl/clip.mp4", ContentType = "video/mp4", Bytes = 1000, Author = "Ai đó", License = "CC BY", CreatedAt = DateTimeOffset.UtcNow,
            });
            db.SceneClips.Add(new XuongKenh.Api.Domain.SceneClip
            {
                Id = Guid.CreateVersion7(), VideoId = videoId, SceneId = Guid.NewGuid(), SortOrder = 0,
                AssetId = clipAssetId, Fit = ClipFit.Cover, SpeciesOk = false,
            });
            await db.SaveChangesAsync();
        }

        var blocked = await client.PostAsJsonAsync($"/api/videos/{videoId}/publications", PublishBody(renderId, PublishMode.Now), Json);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blocked.StatusCode);

        await using (var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var clip = await db.SceneClips.FirstAsync(x => x.VideoId == videoId);
            clip.SpeciesOk = true;
            await db.SaveChangesAsync();
        }

        var allowed = await client.PostAsJsonAsync($"/api/videos/{videoId}/publications", PublishBody(renderId, PublishMode.Now), Json);
        Assert.Equal(HttpStatusCode.Accepted, allowed.StatusCode);

        // Chờ việc nền chạy xong hẳn trước khi test kết thúc — máy chủ giả và JobWorker dùng chung cho cả
        // lớp test (IClassFixture), việc còn dở sẽ lọt sang làm sai số đếm của test chạy sau (bài học từ
        // Hai_lan_bam_cung_luc_chi_mot_lan_dang ở trên).
        var publicationId = (await allowed.Content.ReadFromJsonAsync<PublicationDto>(Json))!.Id;
        await WaitForStatusAsync(publicationId, PublicationStatus.Processing, PublicationStatus.Published);
    }

    /// <summary>prompt 18 mục 10: video đã kiểm chứng lần nào thì mục "sai" tự tính theo claims, không tin
    /// doneChecks cho mục này nữa — không thì tự đăng được dù còn câu chưa có bằng chứng hay chưa chấp nhận.</summary>
    [Fact]
    public async Task Video_co_cau_chua_co_bang_chung_hay_chua_chap_nhan_thi_khong_dang_duoc()
    {
        await factory.SeedActiveAccountAsync();
        const string narration = "Câu cần kiểm chứng.";
        var sceneId = Guid.CreateVersion7();

        Guid videoId, renderId, claimId;
        await using (var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var store = scope.ServiceProvider.GetRequiredService<IMediaStore>();
            var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
            var now = clock.GetUtcNow();
            var channelId = await db.Channels.Select(x => x.Id).FirstAsync();

            var video = new Video
            {
                Id = Guid.CreateVersion7(now), ChannelId = channelId, Title = "Video thử sai", Stage = VideoStage.Ready,
                Scenes = [new XuongKenh.Api.Domain.Scene { Id = sceneId, Narration = narration }],
                DoneChecks = [.. Catalog.PrePublishChecks], CreatedAt = now, UpdatedAt = now,
            };
            db.Videos.Add(video);
            await db.SaveChangesAsync();

            var settings = await EditState.EnsureSettingsAsync(db, video.Id, CancellationToken.None);
            var plan = await RenderInputBuilder.BuildAsync(db, video, settings, RenderProfile.Final, CancellationToken.None);
            var hash = RenderInputBuilder.Hash(plan.Inputs);

            var assetId = Guid.CreateVersion7(now);
            var relative = store.RelativePath(assetId, "", "mp4");
            var fullPath = store.Resolve(relative);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            await File.WriteAllBytesAsync(fullPath, FakeFile(1000));
            db.MediaAssets.Add(new MediaAsset
            {
                Id = assetId, Kind = MediaKind.Render, Origin = MediaOrigin.Render, Status = MediaStatus.Ready, Title = "Bản cuối",
                FilePath = relative, ContentType = "video/mp4", Bytes = 1000, CreatedAt = now,
            });
            var render = new Render { Id = Guid.CreateVersion7(now), VideoId = video.Id, Profile = RenderProfile.Final, AssetId = assetId, InputHash = hash, CreatedAt = now };
            db.Renders.Add(render);

            var claim = new XuongKenh.Api.Domain.NarrationClaim
            {
                Id = Guid.CreateVersion7(now), VideoId = video.Id, SceneId = sceneId, Text = narration,
                Verdict = XuongKenh.Api.Domain.Verdict.Missing, NarrationHash = XuongKenh.Api.Services.Text.NarrationHash(narration), CreatedAt = now,
            };
            db.Claims.Add(claim);
            await db.SaveChangesAsync();

            videoId = video.Id;
            renderId = render.Id;
            claimId = claim.Id;
        }

        var blocked = await client.PostAsJsonAsync($"/api/videos/{videoId}/publications", PublishBody(renderId, PublishMode.Now), Json);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blocked.StatusCode);

        var accept = await client.PostAsync($"/api/claims/{claimId}/accept", null);
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);

        var allowed = await client.PostAsJsonAsync($"/api/videos/{videoId}/publications", PublishBody(renderId, PublishMode.Now), Json);
        Assert.Equal(HttpStatusCode.Accepted, allowed.StatusCode);

        var publicationId = (await allowed.Content.ReadFromJsonAsync<PublicationDto>(Json))!.Id;
        await WaitForStatusAsync(publicationId, PublicationStatus.Processing, PublicationStatus.Published);
    }

    [Fact]
    public async Task Huy_khi_da_nhan_du_tep_thi_dat_rieng_tu_va_bo_lich_hen()
    {
        await factory.SeedActiveAccountAsync();
        var (videoId, renderId) = await SeedPublishableVideoAsync(FakeFile(1000));
        var response = await client.PostAsJsonAsync($"/api/videos/{videoId}/publications",
            PublishBody(renderId, PublishMode.Schedule, DateTimeOffset.UtcNow.AddHours(2)), Json);
        var publicationId = (await response.Content.ReadFromJsonAsync<PublicationDto>(Json))!.Id;

        await WaitForStatusAsync(publicationId, PublicationStatus.Processing, PublicationStatus.Scheduled, PublicationStatus.Published);

        string? updateBody = null;
        factory.YouTube.Respond = req =>
        {
            if (req.Method == HttpMethod.Put && req.RequestUri!.AbsolutePath.EndsWith("/videos", StringComparison.Ordinal))
                updateBody = req.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            return factory.YouTube.HandleDefault(req);
        };

        var cancelResponse = await client.PostAsync($"/api/publications/{publicationId}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelResponse.StatusCode);
        var dto = await cancelResponse.Content.ReadFromJsonAsync<PublicationDto>(Json);
        Assert.Equal(PublicationStatus.Canceled, dto!.Status);
        Assert.NotNull(updateBody);
        Assert.Contains("\"privacyStatus\":\"private\"", updateBody, StringComparison.Ordinal);
    }

    private static async Task WaitForConditionAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++) await Task.Delay(50);
    }

    /// <summary>JobQueue.FailAsync lùi lần thử lại 30 giây (power(4, attempts-1)); test không chờ thật
    /// từng đó, chỉ nhảy run_at về hiện tại ngay sau khi chắc chắn việc đã thật sự chuyển về Queued.</summary>
    private async Task SkipRetryBackoffAsync(Guid videoId)
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Job? job = null;
        for (var i = 0; i < 200; i++)
        {
            job = await db.Jobs.FirstOrDefaultAsync(x => x.VideoId == videoId && x.Type == "PublishYouTube");
            if (job is { Status: JobStatus.Queued }) break;
            await Task.Delay(50);
        }
        if (job is not { Status: JobStatus.Queued }) throw new TimeoutException("Việc chưa kịp chuyển về Queued để thử lại");
        job.RunAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();
    }

    private async Task<Job> WaitForJobAsync(AppDbContext db, Guid videoId)
    {
        for (var i = 0; i < 100; i++)
        {
            var job = await db.Jobs.AsNoTracking().FirstOrDefaultAsync(x => x.VideoId == videoId && x.Type == "PublishYouTube");
            if (job is not null) return job;
            await Task.Delay(50);
        }
        throw new TimeoutException("Không thấy việc PublishYouTube được xếp");
    }

    private async Task<PublicationDto> WaitForStatusAsync(Guid publicationId, params PublicationStatus[] anyOf)
    {
        for (var i = 0; i < 200; i++)
        {
            await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var pub = await db.Publications.AsNoTracking().FirstOrDefaultAsync(x => x.Id == publicationId);
            if (pub is not null && anyOf.Contains(pub.Status))
                return new PublicationDto(pub.Id, pub.Platform, pub.Mode, pub.Status, pub.Title, pub.PublishAt, "", pub.Error, null, pub.UpdatedAt);
            if (pub is { Status: PublicationStatus.Failed }) throw new Exception($"Lần đăng lỗi ngoài ý muốn: {pub.Error}");
            await Task.Delay(50);
        }
        throw new TimeoutException("Lần đăng chưa tới trạng thái mong đợi kịp thời gian chờ");
    }
}
