using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;
using XuongKenh.Api.Services.Media;
using XuongKenh.Api.Services.Render;

namespace XuongKenh.Tests;

/// <summary>Test dựng MP4 thật, cần FFmpeg (docs/09 mục 1): máy không có thì bỏ qua, không báo đạt.</summary>
public class RenderVideoTests(ApiFactory factory) : IClassFixture<ApiFactory>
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

    private static async Task MakeLandscapeVideoAsync(string path, double seconds = 3)
    {
        var info = new ProcessStartInfo("ffmpeg") { RedirectStandardError = true, UseShellExecute = false };
        foreach (var a in new[]
        {
            "-y", "-f", "lavfi", "-i", $"testsrc2=size=640x360:rate=30:duration={seconds.ToString(CultureInfo.InvariantCulture)}",
            "-c:v", "libx264", "-pix_fmt", "yuv420p", path,
        }) info.ArgumentList.Add(a);
        using var process = Process.Start(info)!;
        await process.WaitForExitAsync();
    }

    private static async Task MakeImageAsync(string path)
    {
        var info = new ProcessStartInfo("ffmpeg") { RedirectStandardError = true, UseShellExecute = false };
        foreach (var a in new[] { "-y", "-f", "lavfi", "-i", "testsrc2=size=640x360", "-frames:v", "1", path }) info.ArgumentList.Add(a);
        using var process = Process.Start(info)!;
        await process.WaitForExitAsync();
    }

    private static async Task MakeToneAsync(string path, double silenceSeconds, double toneSeconds)
    {
        var info = new ProcessStartInfo("ffmpeg") { RedirectStandardError = true, UseShellExecute = false };
        foreach (var a in new[]
        {
            "-y", "-f", "lavfi", "-i", "anullsrc=r=48000:cl=mono", "-f", "lavfi", "-i", "sine=frequency=440:sample_rate=48000",
            "-filter_complex",
            $"[0:a]atrim=duration={silenceSeconds}[s1];[1:a]atrim=duration={toneSeconds}[tone];[0:a]atrim=duration={silenceSeconds}[s2];" +
            "[s1][tone][s2]concat=n=3:v=0:a=1[out]",
            "-map", "[out]", path,
        }) info.ArgumentList.Add(a);
        using var process = Process.Start(info)!;
        await process.WaitForExitAsync();
    }

    private async Task<MediaDto> UploadMediaAsync(string path, string fileName, string kind)
    {
        using var content = new MultipartFormDataContent();
        await using var stream = File.OpenRead(path);
        content.Add(new StreamContent(stream), "file", fileName);
        content.Add(new StringContent(kind), "kind");
        var response = await client.PostAsync("/api/media", content);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<MediaDto>(Json))!;
    }

    private async Task<MediaDto> WaitMediaReadyAsync(Guid mediaId)
    {
        MediaDto media = null!;
        for (var i = 0; i < 60; i++)
        {
            media = (await client.GetFromJsonAsync<MediaDto>($"/api/media/{mediaId}", Json))!;
            if (media.Status != MediaStatus.Processing) return media;
            await Task.Delay(500);
        }
        throw new TimeoutException("Xử lý tệp không xong kịp");
    }

    private async Task UploadVoiceAsync(Guid videoId, Guid sceneId, string path, string narration)
    {
        using var content = new MultipartFormDataContent();
        await using var stream = File.OpenRead(path);
        content.Add(new StreamContent(stream), "file", "giong.wav");
        content.Add(new StringContent(narration), "narration");
        content.Add(new StringContent("recording"), "origin");
        var response = await client.PostAsync($"/api/videos/{videoId}/scenes/{sceneId}/voice", content);
        response.EnsureSuccessStatusCode();
    }

    private async Task WaitVoiceSelectedAsync(Guid videoId, Guid sceneId)
    {
        for (var i = 0; i < 60; i++)
        {
            var scenes = (await client.GetFromJsonAsync<List<SceneVoiceDto>>($"/api/videos/{videoId}/voice", Json))!;
            var scene = scenes.FirstOrDefault(x => x.SceneId == sceneId);
            if (scene is not null && scene.Takes.Any(x => x.IsSelected && x.Status == MediaStatus.Ready)) return;
            await Task.Delay(500);
        }
        throw new TimeoutException("Giọng không xử lý xong kịp");
    }

    private async Task<JobDto> WaitJobAsync(Guid jobId)
    {
        for (var i = 0; i < 120; i++)
        {
            var job = await client.GetFromJsonAsync<JobDto>($"/api/jobs/{jobId}", Json);
            if (job is not null && job.Status is JobStatus.Done or JobStatus.Failed or JobStatus.Canceled) return job;
            await Task.Delay(1000);
        }
        throw new TimeoutException("Việc dựng không xong kịp");
    }

    /// <summary>3 cảnh: hai cảnh có lời (một clip ngang cắt đầy, một clip ngang nền mờ, mỗi cảnh một giọng thu
    /// thật) và một cảnh không lời dùng ảnh. Trả về video đã đủ điều kiện xuất.</summary>
    private async Task<VideoDto> SetupThreeSceneVideoAsync(List<string> tempFiles)
    {
        var channelId = (await client.GetFromJsonAsync<List<ChannelDto>>("/api/channels", Json))!.First().Id;
        var created = await client.PostAsJsonAsync("/api/videos", new CreateVideoRequest(channelId, null), Json);
        var video = (await created.Content.ReadFromJsonAsync<VideoDto>(Json))!;

        List<Scene> scenes =
        [
            new() { Narration = "Một câu thử dựng video thứ nhất.", OnScreenText = "Cảnh một" },
            new() { Narration = "Một câu thử dựng video thứ hai.", OnScreenText = "Cảnh hai" },
            new() { Narration = "", OnScreenText = "Cảnh ba không lời" },
        ];
        var request = new UpdateVideoRequest(video.Version, video.Title, video.Stage, video.PublishDate, scenes,
            video.Caption, video.Tags, video.Facts, video.Sources, video.AiDraft, video.Credits, video.DoneChecks, video.Posts, video.SpeciesId, video.HookType, video.SeriesId, video.EpisodeNo);
        var put = await client.PutAsJsonAsync($"/api/videos/{video.Id}", request, Json);
        put.EnsureSuccessStatusCode();
        video = (await put.Content.ReadFromJsonAsync<VideoDto>(Json))!;

        var clipAPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.mp4");
        var clipBPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.mp4");
        var imagePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.jpg");
        var voiceAPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.wav");
        var voiceBPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.wav");
        tempFiles.AddRange([clipAPath, clipBPath, imagePath, voiceAPath, voiceBPath]);

        await Task.WhenAll(
            MakeLandscapeVideoAsync(clipAPath),
            MakeLandscapeVideoAsync(clipBPath),
            MakeImageAsync(imagePath),
            MakeToneAsync(voiceAPath, silenceSeconds: 0.2, toneSeconds: 1),
            MakeToneAsync(voiceBPath, silenceSeconds: 0.2, toneSeconds: 1));

        var clipA = await WaitMediaReadyAsync((await UploadMediaAsync(clipAPath, "a.mp4", "video")).Id);
        var clipB = await WaitMediaReadyAsync((await UploadMediaAsync(clipBPath, "b.mp4", "video")).Id);
        var image = await WaitMediaReadyAsync((await UploadMediaAsync(imagePath, "c.jpg", "image")).Id);

        await UploadVoiceAsync(video.Id, video.Scenes[0].Id, voiceAPath, video.Scenes[0].Narration);
        await WaitVoiceSelectedAsync(video.Id, video.Scenes[0].Id);
        await UploadVoiceAsync(video.Id, video.Scenes[1].Id, voiceBPath, video.Scenes[1].Narration);
        await WaitVoiceSelectedAsync(video.Id, video.Scenes[1].Id);

        (await client.PutAsJsonAsync($"/api/videos/{video.Id}/scenes/{video.Scenes[0].Id}/clips",
            new List<ClipDto> { new(clipA.Id, 0, null, ClipFit.Cover, 0.5, false) }, Json)).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync($"/api/videos/{video.Id}/scenes/{video.Scenes[1].Id}/clips",
            new List<ClipDto> { new(clipB.Id, 0, null, ClipFit.Blur, 0.5, false) }, Json)).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync($"/api/videos/{video.Id}/scenes/{video.Scenes[2].Id}/clips",
            new List<ClipDto> { new(image.Id, 0, 2000, ClipFit.Cover, 0.5, false) }, Json)).EnsureSuccessStatusCode();

        return video;
    }

    private static async Task<(int Width, int Height, int Frames, int? AudioSampleRate)> ProbeAsync(string path)
    {
        var info = new ProcessStartInfo("ffprobe") { RedirectStandardOutput = true, UseShellExecute = false };
        foreach (var a in new[] { "-v", "quiet", "-count_frames", "-print_format", "json", "-show_streams", path }) info.ArgumentList.Add(a);
        using var process = Process.Start(info)!;
        var stdout = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        using var doc = JsonDocument.Parse(stdout);
        var streams = doc.RootElement.GetProperty("streams").EnumerateArray().ToList();
        var video = streams.First(x => x.GetProperty("codec_type").GetString() == "video");
        var audio = streams.FirstOrDefault(x => x.GetProperty("codec_type").GetString() == "audio");
        return (video.GetProperty("width").GetInt32(), video.GetProperty("height").GetInt32(),
            int.Parse(video.GetProperty("nb_read_frames").GetString()!),
            audio.ValueKind != JsonValueKind.Undefined ? int.Parse(audio.GetProperty("sample_rate").GetString()!) : null);
    }

    private static async Task<double?> MeasureLoudnessAsync(string path)
    {
        var info = new ProcessStartInfo("ffmpeg") { RedirectStandardError = true, UseShellExecute = false };
        foreach (var a in new[] { "-nostdin", "-i", path, "-af", "ebur128", "-f", "null", "-" }) info.ArgumentList.Add(a);
        using var process = Process.Start(info)!;
        var stderr = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        // ebur128 in liên tục "I: ... LUFS" khi đang chạy (độ lớn tạm thời tới lúc đó, rất thấp lúc đầu clip) rồi
        // mới in khối "Summary" ở cuối cùng: phải lấy khớp CUỐI CÙNG, không phải khớp đầu tiên.
        var match = Regex.Matches(stderr, @"I:\s*(-?\d+(?:\.\d+)?) LUFS").LastOrDefault();
        return match is null ? null : double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    private async Task<string> ResolveAssetPathAsync(Guid assetId)
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var store = scope.ServiceProvider.GetRequiredService<IMediaStore>();
        var path = await db.MediaAssets.AsNoTracking().Where(x => x.Id == assetId).Select(x => x.FilePath).FirstAsync();
        return store.Resolve(path);
    }

    [SkippableFact]
    public async Task Dung_ban_cuoi_dung_kich_thuoc_so_khung_tieng_va_do_lon_am_luong()
    {
        Skip.IfNot(HasFfmpeg(), "Máy không có FFmpeg");
        List<string> tempFiles = [];
        var video = await SetupThreeSceneVideoAsync(tempFiles);

        try
        {
            var edit = await client.GetFromJsonAsync<EditDto>($"/api/videos/{video.Id}/edit", Json);
            Assert.True(edit!.CanRender);
            var expectedFrames = edit.Scenes.Sum(x => x.Frames);

            var postResponse = await client.PostAsJsonAsync($"/api/videos/{video.Id}/renders", new CreateRenderRequest(RenderProfile.Final), Json);
            Assert.Equal(HttpStatusCode.Accepted, postResponse.StatusCode);
            var render = (await postResponse.Content.ReadFromJsonAsync<RenderDto>(Json))!;

            var job = await WaitJobAsync(render.JobId!.Value);
            Assert.True(job.Status == JobStatus.Done, $"Việc dựng lỗi: {job.Error}");

            var renders = (await client.GetFromJsonAsync<List<RenderDto>>($"/api/videos/{video.Id}/renders", Json))!;
            var finished = Assert.Single(renders, x => x.Id == render.Id);
            Assert.NotNull(finished.AssetId);
            Assert.False(finished.IsOutdated);

            var outputPath = await ResolveAssetPathAsync(finished.AssetId!.Value);
            var probe = await ProbeAsync(outputPath);
            Assert.Equal(1080, probe.Width);
            Assert.Equal(1920, probe.Height);
            Assert.Equal(expectedFrames, probe.Frames);
            Assert.Equal(48000, probe.AudioSampleRate);

            var loudness = await MeasureLoudnessAsync(outputPath);
            Assert.NotNull(loudness);
            Assert.InRange(loudness!.Value, -15, -13);
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{video.Id}");
            foreach (var path in tempFiles) File.Delete(path);
        }
    }

    [SkippableFact]
    public async Task Xuat_lai_khong_doi_gi_thi_tra_ve_ban_cu_khong_dung_lai()
    {
        Skip.IfNot(HasFfmpeg(), "Máy không có FFmpeg");
        List<string> tempFiles = [];
        var video = await SetupThreeSceneVideoAsync(tempFiles);

        try
        {
            var first = (await (await client.PostAsJsonAsync($"/api/videos/{video.Id}/renders",
                new CreateRenderRequest(RenderProfile.Final), Json)).Content.ReadFromJsonAsync<RenderDto>(Json))!;
            await WaitJobAsync(first.JobId!.Value);

            var second = await client.PostAsJsonAsync($"/api/videos/{video.Id}/renders", new CreateRenderRequest(RenderProfile.Final), Json);
            Assert.Equal(HttpStatusCode.OK, second.StatusCode); // Không phải 202: không dựng lại, trả bản cũ luôn.
            var reused = (await second.Content.ReadFromJsonAsync<RenderDto>(Json))!;
            Assert.Equal(first.Id, reused.Id);

            var renders = (await client.GetFromJsonAsync<List<RenderDto>>($"/api/videos/{video.Id}/renders", Json))!;
            Assert.Single(renders); // Không có bản dựng thứ hai nào được tạo thêm.
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{video.Id}");
            foreach (var path in tempFiles) File.Delete(path);
        }
    }

    [SkippableFact]
    public async Task Sua_mot_canh_roi_xuat_lai_chi_doan_cua_canh_do_duoc_dung_lai()
    {
        Skip.IfNot(HasFfmpeg(), "Máy không có FFmpeg");
        List<string> tempFiles = [];
        var video = await SetupThreeSceneVideoAsync(tempFiles);
        var store = factory.Services.GetRequiredService<IMediaStore>();

        try
        {
            var first = (await (await client.PostAsJsonAsync($"/api/videos/{video.Id}/renders",
                new CreateRenderRequest(RenderProfile.Final), Json)).Content.ReadFromJsonAsync<RenderDto>(Json))!;
            await WaitJobAsync(first.JobId!.Value);
            var segmentsBefore = Directory.GetFiles(store.SegmentsDirectory).Select(Path.GetFileName).ToHashSet();

            // Chỉ đổi điểm giữ lại khi cắt dọc (focusX) của clip ngang cảnh 1, hai cảnh kia giữ nguyên.
            var editBefore = await client.GetFromJsonAsync<EditDto>($"/api/videos/{video.Id}/edit", Json);
            var sceneOneClip = editBefore!.Scenes[0].Clips[0];
            (await client.PutAsJsonAsync($"/api/videos/{video.Id}/scenes/{video.Scenes[0].Id}/clips",
                new List<ClipDto> { sceneOneClip with { FocusX = 0.9 } }, Json)).EnsureSuccessStatusCode();

            var renderListBefore = (await client.GetFromJsonAsync<List<RenderDto>>($"/api/videos/{video.Id}/renders", Json))!;
            Assert.True(Assert.Single(renderListBefore, x => x.Id == first.Id).IsOutdated);

            var second = (await (await client.PostAsJsonAsync($"/api/videos/{video.Id}/renders",
                new CreateRenderRequest(RenderProfile.Final), Json)).Content.ReadFromJsonAsync<RenderDto>(Json))!;
            await WaitJobAsync(second.JobId!.Value);

            var segmentsAfter = Directory.GetFiles(store.SegmentsDirectory).Select(Path.GetFileName).ToHashSet();
            var newSegments = segmentsAfter.Except(segmentsBefore).ToList();
            Assert.Single(newSegments); // Chỉ đoạn của cảnh vừa sửa được dựng lại, hai đoạn kia dùng lại từ lần trước.
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{video.Id}");
            foreach (var path in tempFiles) File.Delete(path);
        }
    }

    // Tự kiểm tra mục 4 (hủy giữa chừng): không viết test tự động được một cách không mong manh, vì cancel_requested
    // chỉ được JobWorker đọc mỗi 20 giây một lần (nhịp tim), còn một lần dựng với clip giả nhỏ của test thường xong
    // trong vài giây — chạy thật sẽ luôn xong trước khi nhịp tim kịp hủy. Giống cách prompt 03 đã chấp nhận kiểm tay
    // qua Docker cho đường "worker chết" (cũng phụ thuộc vào thời gian thật của vòng dọn), mục này kiểm tay qua
    // Docker: xem docs/NHAT-KY.md mục 07.
}
