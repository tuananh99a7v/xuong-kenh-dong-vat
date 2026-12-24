using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;
using XuongKenh.Api.Services.Render;

namespace XuongKenh.Tests;

/// <summary>Test đường POST/GET renders không cần FFmpeg thật: chèn thẳng MediaAsset đã "Ready" qua DbContext
/// (như EditEndpointTests), chỉ việc nền chạy nền sau đó mới cần FFmpeg (và sẽ tự lỗi vô hại nếu máy không có).</summary>
public class RenderEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private readonly HttpClient client = factory.CreateClient();

    private async Task<Guid> SeedMediaAsync(int? durationMs = 5000, string sourceUrl = "https://example.org/clip")
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var id = Guid.CreateVersion7();
        db.MediaAssets.Add(new MediaAsset
        {
            Id = id, Kind = MediaKind.Video, Origin = MediaOrigin.Upload, Status = MediaStatus.Ready, Title = "clip",
            FilePath = $"{id:N}"[..2] + $"/{id:N}.mp4", ContentType = "video/mp4", Bytes = 1000, DurationMs = durationMs,
            Author = "Ai đó", License = "CC BY", SourceUrl = sourceUrl, CreatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
        return id;
    }

    private async Task<VideoDto> CreateVideoAsync()
    {
        var channelId = (await client.GetFromJsonAsync<List<ChannelDto>>("/api/channels", Json))!.First().Id;
        var created = await client.PostAsJsonAsync("/api/videos", new CreateVideoRequest(channelId, null), Json);
        return (await created.Content.ReadFromJsonAsync<VideoDto>(Json))!;
    }

    private Task<HttpResponseMessage> PostRenderAsync(Guid videoId, RenderProfile profile = RenderProfile.Final) =>
        client.PostAsJsonAsync($"/api/videos/{videoId}/renders", new CreateRenderRequest(profile), Json);

    [Fact]
    public async Task Canh_chua_co_clip_thi_xuat_tra_422_kem_danh_sach_van_de()
    {
        var video = await CreateVideoAsync();
        try
        {
            var response = await PostRenderAsync(video.Id);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("Cảnh chưa có clip", body);
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{video.Id}");
        }
    }

    [Fact]
    public async Task Du_dieu_kien_thi_xuat_tra_202_kem_so_khung_tung_canh()
    {
        var video = await CreateVideoAsync();
        var sceneId = video.Scenes[0].Id;
        var clip = await SeedMediaAsync();

        try
        {
            var put = await client.PutAsJsonAsync($"/api/videos/{video.Id}/scenes/{sceneId}/clips",
                new List<ClipDto> { new(clip, 0, 2000, ClipFit.Cover, 0.5, false) }, Json);
            put.EnsureSuccessStatusCode();

            var response = await PostRenderAsync(video.Id);
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
            var render = (await response.Content.ReadFromJsonAsync<RenderDto>(Json))!;
            Assert.Equal(RenderProfile.Final, render.Profile);
            Assert.NotNull(render.JobId);
            Assert.Null(render.AssetId);

            await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.Renders.AsNoTracking().FirstAsync(x => x.Id == render.Id);
            Assert.Equal(60, Assert.Single(row.Scenes).Frames); // 2.000 ms không lời = 60 khung.
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{video.Id}");
        }
    }

    [Fact]
    public async Task Sua_clip_sau_khi_xuat_thi_isOutdated_thanh_dung()
    {
        var video = await CreateVideoAsync();
        var sceneId = video.Scenes[0].Id;
        var clip = await SeedMediaAsync();

        try
        {
            await client.PutAsJsonAsync($"/api/videos/{video.Id}/scenes/{sceneId}/clips",
                new List<ClipDto> { new(clip, 0, 2000, ClipFit.Cover, 0.5, false) }, Json);
            var render = (await (await PostRenderAsync(video.Id)).Content.ReadFromJsonAsync<RenderDto>(Json))!;

            var before = (await client.GetFromJsonAsync<List<RenderDto>>($"/api/videos/{video.Id}/renders", Json))!;
            Assert.False(Assert.Single(before, x => x.Id == render.Id).IsOutdated);

            // Đổi điểm giữ lại khi cắt dọc: không đổi độ dài cảnh nhưng đổi RenderClipInput, nên băm phải đổi.
            await client.PutAsJsonAsync($"/api/videos/{video.Id}/scenes/{sceneId}/clips",
                new List<ClipDto> { new(clip, 0, 2000, ClipFit.Cover, 0.9, false) }, Json);

            var after = (await client.GetFromJsonAsync<List<RenderDto>>($"/api/videos/{video.Id}/renders", Json))!;
            Assert.True(Assert.Single(after, x => x.Id == render.Id).IsOutdated);
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{video.Id}");
        }
    }

    [Fact]
    public async Task Goi_dung_co_kich_ban_phu_de_va_nguon_canh_khong_can_ffmpeg()
    {
        var video = await CreateVideoAsync();
        var sceneId = video.Scenes[0].Id;
        var clip = await SeedMediaAsync(sourceUrl: "https://example.org/con-cho");

        try
        {
            await client.PutAsJsonAsync($"/api/videos/{video.Id}/scenes/{sceneId}/clips",
                new List<ClipDto> { new(clip, 0, 2000, ClipFit.Cover, 0.5, false) }, Json);

            var response = await client.GetAsync($"/api/videos/{video.Id}/package.zip");
            response.EnsureSuccessStatusCode();
            Assert.Equal("application/zip", response.Content.Headers.ContentType!.MediaType);

            await using var stream = await response.Content.ReadAsStreamAsync();
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
            var names = zip.Entries.Select(e => e.FullName).ToList();
            Assert.Contains("kich-ban.txt", names);
            Assert.Contains("phu-de.srt", names);
            Assert.Contains("nguon-canh.txt", names);
            // Tệp clip giả (SeedMediaAsync không ghi tệp thật) bị bỏ qua chứ không làm hỏng cả gói.
            Assert.DoesNotContain(names, n => n.StartsWith("01-canh/"));

            var nguonCanh = zip.GetEntry("nguon-canh.txt")!;
            using var reader = new StreamReader(nguonCanh.Open());
            Assert.Contains("https://example.org/con-cho", await reader.ReadToEndAsync());
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{video.Id}");
        }
    }
}
