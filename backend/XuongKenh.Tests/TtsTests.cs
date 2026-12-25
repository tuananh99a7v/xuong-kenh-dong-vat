using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;
using XuongKenh.Api.Jobs;
using XuongKenh.Api.Services.Voice;

namespace XuongKenh.Tests;

/// <summary>Test với máy chủ giả cho Azure Speech (docs/09 mục 1): không bao giờ gọi Azure thật.</summary>
public class TtsTests(TtsTestFactory factory) : IClassFixture<TtsTestFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private readonly HttpClient client = factory.CreateClient();

    private static byte[] FakeWav() => [0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0, 0x57, 0x41, 0x56, 0x45];

    [Fact]
    public async Task Ssml_dung_voi_ky_tu_dac_biet_va_dau_tieng_viet()
    {
        string? sentSsml = null;
        factory.Azure.Respond = request =>
        {
            sentSsml = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(FakeWav()) };
        };

        var request = new TtsPreviewRequest("Cá \"heo\" & cá <voi> ở Đà Nẵng, dài 13.560 mét", "vi-VN-HoaiMyNeural", 1);
        var response = await client.PostAsJsonAsync("/api/tts/preview", request, Json);
        response.EnsureSuccessStatusCode();

        Assert.NotNull(sentSsml);
        var doc = XDocument.Parse(sentSsml); // ném lỗi nếu SSML vỡ định dạng
        var ns = (XNamespace)"http://www.w3.org/2001/10/synthesis";
        var voiceEl = doc.Root!.Element(ns + "voice")!;
        Assert.Equal("vi-VN-HoaiMyNeural", voiceEl.Attribute("name")!.Value);
        var spoken = voiceEl.Element(ns + "prosody")!.Value;
        Assert.Contains("Cá \"heo\" & cá <voi> ở Đà Nẵng", spoken);
        Assert.DoesNotContain("13.560", spoken); // đã bỏ dấu chấm hàng nghìn trước khi gửi
        Assert.Contains("13560", spoken);
    }

    [Fact]
    public async Task Preview_cat_toi_da_200_ky_tu()
    {
        string? sentSsml = null;
        factory.Azure.Respond = request =>
        {
            sentSsml = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(FakeWav()) };
        };

        var longText = string.Concat(Enumerable.Repeat("một hai ba ", 40)); // > 200 ký tự
        var request = new TtsPreviewRequest(longText, "vi-VN-HoaiMyNeural", 1);
        (await client.PostAsJsonAsync("/api/tts/preview", request, Json)).EnsureSuccessStatusCode();

        var ns = (XNamespace)"http://www.w3.org/2001/10/synthesis";
        var spoken = XDocument.Parse(sentSsml!).Root!.Element(ns + "voice")!.Element(ns + "prosody")!.Value;
        Assert.True(spoken.Length <= 200);
    }

    [Fact]
    public async Task Loi_401_bao_khoa_sai_vung_loi_429_bao_thu_lai_sau()
    {
        factory.Azure.Respond = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);
        var unauthorized = await client.PostAsJsonAsync("/api/tts/preview", new TtsPreviewRequest("Xin chào", "v", 1), Json);
        Assert.Equal(HttpStatusCode.BadGateway, unauthorized.StatusCode);
        Assert.Contains("Khóa Azure", await unauthorized.Content.ReadAsStringAsync());

        factory.Azure.Respond = _ => new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        var limited = await client.PostAsJsonAsync("/api/tts/preview", new TtsPreviewRequest("Xin chào", "v", 1), Json);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
    }

    [Fact]
    public async Task Muoi_lan_goi_song_song_cong_dung_so_ky_tu()
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();

        var before = await client.GetFromJsonAsync<TtsUsageDto>("/api/tts/usage", Json);

        await Task.WhenAll(Enumerable.Range(0, 10).Select(async _ =>
        {
            using var innerScope = factory.Services.CreateScope();
            var db = innerScope.ServiceProvider.GetRequiredService<AppDbContext>();
            await TtsUsageTracker.AddAsync(db, "Azure", 100, clock, CancellationToken.None);
        }));

        var after = await client.GetFromJsonAsync<TtsUsageDto>("/api/tts/usage", Json);
        Assert.Equal(before!.Characters + 1000, after!.Characters);
    }

    [Fact]
    public async Task Canh_da_co_lan_doc_cung_loi_cung_giong_thi_chon_lai_khong_goi_Azure()
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var channelId = (await client.GetFromJsonAsync<List<ChannelDto>>("/api/channels", Json))!.First().Id;
        var created = await client.PostAsJsonAsync("/api/videos", new CreateVideoRequest(channelId, null), Json);
        var video = (await created.Content.ReadFromJsonAsync<VideoDto>(Json))!;
        var sceneId = video.Scenes[0].Id;

        try
        {
            var narration = "Một câu đọc bằng giọng máy.";
            video.Scenes[0].Narration = narration;
            await client.PutAsJsonAsync($"/api/videos/{video.Id}", new UpdateVideoRequest(video.Version, video.Title, video.Stage,
                video.PublishDate, video.Scenes, video.Caption, video.Tags, video.Facts,
                video.Sources, video.AiDraft, video.Credits, video.DoneChecks, video.Posts, video.SpeciesId, video.HookType, video.SeriesId, video.EpisodeNo), Json);

            var assetId = Guid.CreateVersion7();
            db.MediaAssets.Add(new MediaAsset
            {
                Id = assetId, Kind = MediaKind.Audio, Origin = MediaOrigin.Tts, Status = MediaStatus.Ready,
                FilePath = $"{assetId:N}"[..2] + $"/{assetId:N}.wav", ContentType = "audio/wav", Bytes = 100, DurationMs = 1000,
                CreatedAt = DateTimeOffset.UtcNow,
            });
            var voiceName = SynthesizeVoiceHandler.VoiceName("vi-VN-HoaiMyNeural", 1.0);
            db.VoiceTakes.Add(new VoiceTake
            {
                Id = Guid.CreateVersion7(), VideoId = video.Id, SceneId = sceneId, AssetId = assetId,
                NarrationHash = XuongKenh.Api.Services.Text.NarrationHash(narration), VoiceName = voiceName,
                IsSelected = false, CreatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync();

            var callsBefore = factory.Azure.Calls;
            var handler = scope.ServiceProvider.GetRequiredService<SynthesizeVoiceHandler>();
            var context = new JobContext(Guid.NewGuid(), video.Id,
                JsonSerializer.Serialize(new SynthesizeVoicePayload(video.Id, sceneId, "vi-VN-HoaiMyNeural", 1.0), Json));
            await handler.RunAsync(context, CancellationToken.None);

            Assert.Equal(callsBefore, factory.Azure.Calls); // không gọi Azure thêm lần nào
            var selected = await db.VoiceTakes.AsNoTracking().FirstAsync(x => x.VideoId == video.Id && x.SceneId == sceneId && x.IsSelected);
            Assert.Equal(assetId, selected.AssetId);
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{video.Id}");
        }
    }

    [Fact]
    public async Task Doc_ca_video_khong_dong_de_giong_nguoi_that()
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var channelId = (await client.GetFromJsonAsync<List<ChannelDto>>("/api/channels", Json))!.First().Id;
        var created = await client.PostAsJsonAsync("/api/videos", new CreateVideoRequest(channelId, null), Json);
        var video = (await created.Content.ReadFromJsonAsync<VideoDto>(Json))!;
        var sceneId = video.Scenes[0].Id;

        try
        {
            var narration = "Lời đọc của người thật.";
            video.Scenes[0].Narration = narration;
            await client.PutAsJsonAsync($"/api/videos/{video.Id}", new UpdateVideoRequest(video.Version, video.Title, video.Stage,
                video.PublishDate, video.Scenes, video.Caption, video.Tags, video.Facts,
                video.Sources, video.AiDraft, video.Credits, video.DoneChecks, video.Posts, video.SpeciesId, video.HookType, video.SeriesId, video.EpisodeNo), Json);

            var assetId = Guid.CreateVersion7();
            db.MediaAssets.Add(new MediaAsset
            {
                Id = assetId, Kind = MediaKind.Audio, Origin = MediaOrigin.Recording, Status = MediaStatus.Ready,
                FilePath = $"{assetId:N}"[..2] + $"/{assetId:N}.wav", ContentType = "audio/wav", Bytes = 100, DurationMs = 1000,
                CreatedAt = DateTimeOffset.UtcNow,
            });
            db.VoiceTakes.Add(new VoiceTake
            {
                Id = Guid.CreateVersion7(), VideoId = video.Id, SceneId = sceneId, AssetId = assetId,
                NarrationHash = XuongKenh.Api.Services.Text.NarrationHash(narration), VoiceName = "",
                IsSelected = true, CreatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync();

            // Tự động (sceneIds để trống): không đụng cảnh đã có giọng.
            var autoResponse = await client.PostAsJsonAsync($"/api/videos/{video.Id}/voice/tts",
                new TtsEnqueueRequest(null, "vi-VN-HoaiMyNeural", 1), Json);
            autoResponse.EnsureSuccessStatusCode();

            // Chỉ rõ cảnh: vẫn không được thay giọng người thật.
            var explicitResponse = await client.PostAsJsonAsync($"/api/videos/{video.Id}/voice/tts",
                new TtsEnqueueRequest([sceneId], "vi-VN-HoaiMyNeural", 1), Json);
            explicitResponse.EnsureSuccessStatusCode();

            var queuedJobs = await db.Jobs.CountAsync(x => x.VideoId == video.Id && x.Type == "SynthesizeVoice");
            Assert.Equal(0, queuedJobs);

            var stillSelected = await db.VoiceTakes.AsNoTracking().FirstAsync(x => x.VideoId == video.Id && x.SceneId == sceneId && x.IsSelected);
            Assert.Equal(assetId, stillSelected.AssetId);
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{video.Id}");
        }
    }
}
