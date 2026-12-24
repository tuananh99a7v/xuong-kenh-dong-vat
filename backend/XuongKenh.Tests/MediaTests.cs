using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;
using XuongKenh.Api.Services.Media;

namespace XuongKenh.Tests;

/// <summary>Test dựng thật cần FFmpeg trên máy (docs/09 mục 1): không có thì bỏ qua, không báo đạt.</summary>
public class MediaTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private readonly HttpClient client = factory.CreateClient();

    private static bool HasFfmpeg()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("ffmpeg", "-version") { RedirectStandardOutput = true, RedirectStandardError = true });
            return p is not null && p.WaitForExit(3000) && p.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    private static async Task MakeVideoAsync(string path)
    {
        var info = new ProcessStartInfo("ffmpeg") { RedirectStandardError = true, UseShellExecute = false };
        foreach (var a in new[]
        {
            "-y", "-f", "lavfi", "-i", "testsrc2=size=320x240:rate=30:duration=2",
            "-f", "lavfi", "-i", "sine=frequency=440:duration=2",
            "-shortest", "-c:v", "libx264", "-c:a", "aac", path,
        }) info.ArgumentList.Add(a);
        using var process = Process.Start(info)!;
        await process.WaitForExitAsync();
    }

    [SkippableFact]
    public async Task Tai_video_that_doc_dung_kich_thuoc_va_co_ban_xem_nhanh_anh_nho()
    {
        Skip.IfNot(HasFfmpeg(), "Máy không có FFmpeg");
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.mp4");
        await MakeVideoAsync(path);

        try
        {
            var created = await UploadAsync(path, "canh.mp4", "video");
            Assert.Equal(HttpStatusCode.Accepted, created.StatusCode);
            var media = (await created.Content.ReadFromJsonAsync<MediaDto>(Json))!;
            Assert.Equal(320, media.Width);
            Assert.Equal(240, media.Height);
            Assert.InRange(media.DurationMs!.Value, 1500, 2500);

            MediaDto ready = media;
            for (var i = 0; i < 40 && ready.Status != MediaStatus.Ready; i++)
            {
                await Task.Delay(500);
                ready = (await client.GetFromJsonAsync<MediaDto>($"/api/media/{media.Id}", Json))!;
            }
            Assert.Equal(MediaStatus.Ready, ready.Status);

            var preview = await client.GetAsync($"/api/media/{media.Id}/content?variant=preview");
            Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
            var thumb = await client.GetAsync($"/api/media/{media.Id}/content?variant=thumb");
            Assert.Equal(HttpStatusCode.OK, thumb.StatusCode);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [SkippableFact]
    public async Task Tep_gia_dang_duoi_mp4_bi_tu_choi()
    {
        Skip.IfNot(HasFfmpeg(), "Máy không có FFmpeg");

        var html = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.mp4");
        await File.WriteAllTextAsync(html, "<html><body>không phải video</body></html>");
        var htmlResponse = await UploadAsync(html, "a.mp4", "video");
        File.Delete(html);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, htmlResponse.StatusCode);

        var hls = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.mp4");
        await File.WriteAllTextAsync(hls, "#EXTM3U\n#EXT-X-VERSION:3\n#EXTINF:4.0,\nhttps://evil.example/seg1.ts\n#EXT-X-ENDLIST\n");
        var hlsResponse = await UploadAsync(hls, "b.mp4", "video");
        File.Delete(hls);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, hlsResponse.StatusCode);
    }

    [SkippableFact]
    public async Task Yeu_cau_Range_tra_206_va_dung_so_byte()
    {
        Skip.IfNot(HasFfmpeg(), "Máy không có FFmpeg");
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.mp4");
        await MakeVideoAsync(path);

        try
        {
            var created = await UploadAsync(path, "canh.mp4", "video");
            var media = (await created.Content.ReadFromJsonAsync<MediaDto>(Json))!;

            var request = new HttpRequestMessage(HttpMethod.Get, $"/api/media/{media.Id}/content");
            request.Headers.Range = new RangeHeaderValue(0, 99);
            var response = await client.SendAsync(request);

            Assert.Equal(HttpStatusCode.PartialContent, response.StatusCode);
            Assert.Equal(100, (await response.Content.ReadAsByteArrayAsync()).Length);
            var hasNosniff = response.Headers.TryGetValues("X-Content-Type-Options", out var values)
                || response.Content.Headers.TryGetValues("X-Content-Type-Options", out values);
            Assert.True(hasNosniff);
            Assert.Equal("nosniff", values!.First());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Resolve_khong_cho_di_ra_ngoai_khi_kho()
    {
        var store = factory.Services.GetRequiredService<IMediaStore>();
        Assert.Throws<InvalidOperationException>(() => store.Resolve("../../x.mp4"));
        Assert.Throws<InvalidOperationException>(() => store.Resolve("ab/../../../etc/passwd"));
    }

    private async Task<HttpResponseMessage> UploadAsync(string path, string fileName, string kind)
    {
        using var content = new MultipartFormDataContent();
        await using var stream = File.OpenRead(path);
        var fileContent = new StreamContent(stream);
        content.Add(fileContent, "file", fileName);
        content.Add(new StringContent(kind), "kind");
        return await client.PostAsync("/api/media", content);
    }
}
