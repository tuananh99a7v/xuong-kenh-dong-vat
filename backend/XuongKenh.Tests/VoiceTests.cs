using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;

namespace XuongKenh.Tests;

/// <summary>Test dựng thật cần FFmpeg (docs/09 mục 1): máy không có thì bỏ qua, không báo đạt.</summary>
public class VoiceTests(JobTestFactory factory) : IClassFixture<JobTestFactory>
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

    /// <summary>silenceSeconds im lặng ở hai đầu, toneSeconds tiếng 440 Hz ở giữa.</summary>
    private static async Task MakePaddedToneAsync(string path, double silenceSeconds, double toneSeconds)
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

    private static async Task MakeSilenceAsync(string path, double seconds)
    {
        var info = new ProcessStartInfo("ffmpeg") { RedirectStandardError = true, UseShellExecute = false };
        foreach (var a in new[] { "-y", "-f", "lavfi", "-i", $"anullsrc=r=48000:cl=mono:d={seconds}", path })
            info.ArgumentList.Add(a);
        using var process = Process.Start(info)!;
        await process.WaitForExitAsync();
    }

    private async Task<(Guid ChannelId, Guid VideoId, Guid SceneId)> CreateVideoAsync()
    {
        var channelId = (await client.GetFromJsonAsync<List<ChannelDto>>("/api/channels", Json))!.First().Id;
        var created = await client.PostAsJsonAsync("/api/videos", new CreateVideoRequest(channelId, null), Json);
        var video = (await created.Content.ReadFromJsonAsync<VideoDto>(Json))!;
        return (channelId, video.Id, video.Scenes[0].Id);
    }

    private async Task<HttpResponseMessage> UploadVoiceAsync(Guid videoId, Guid sceneId, string path, string narration, string origin = "recording")
    {
        using var content = new MultipartFormDataContent();
        await using var stream = File.OpenRead(path);
        content.Add(new StreamContent(stream), "file", "giong.wav");
        content.Add(new StringContent(narration), "narration");
        content.Add(new StringContent(origin), "origin");
        return await client.PostAsync($"/api/videos/{videoId}/scenes/{sceneId}/voice", content);
    }

    private async Task<SceneVoiceDto> WaitProcessedAsync(Guid videoId, Guid sceneId)
    {
        for (var i = 0; i < 40; i++)
        {
            var scenes = (await client.GetFromJsonAsync<List<SceneVoiceDto>>($"/api/videos/{videoId}/voice", Json))!;
            var scene = scenes.FirstOrDefault(x => x.SceneId == sceneId);
            if (scene is not null && scene.Takes.All(x => x.Status != MediaStatus.Processing)) return scene;
            await Task.Delay(500);
        }
        throw new TimeoutException("Việc xử lý giọng không xong kịp");
    }

    [SkippableFact]
    public async Task Cat_im_lang_hai_dau_dung_khoang_sai_so_200ms()
    {
        Skip.IfNot(HasFfmpeg(), "Máy không có FFmpeg");
        var (_, videoId, sceneId) = await CreateVideoAsync();
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.wav");
        await MakePaddedToneAsync(path, silenceSeconds: 1, toneSeconds: 1);

        try
        {
            var response = await UploadVoiceAsync(videoId, sceneId, path, "Một câu thử");
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
            var scene = await WaitProcessedAsync(videoId, sceneId);
            var take = Assert.Single(scene.Takes);
            Assert.Equal(MediaStatus.Ready, take.Status);
            Assert.InRange(take.DurationMs!.Value, 800, 1200);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [SkippableFact]
    public async Task Thu_hai_lan_lan_sau_duoc_chon_chon_lai_lan_dau_chi_con_mot_lan_duoc_chon()
    {
        Skip.IfNot(HasFfmpeg(), "Máy không có FFmpeg");
        var (_, videoId, sceneId) = await CreateVideoAsync();
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.wav");
        await MakePaddedToneAsync(path, silenceSeconds: 0.2, toneSeconds: 1);

        try
        {
            await UploadVoiceAsync(videoId, sceneId, path, "Lần một");
            var sceneAfterFirst = await WaitProcessedAsync(videoId, sceneId);
            var first = Assert.Single(sceneAfterFirst.Takes);
            Assert.True(first.IsSelected);

            await UploadVoiceAsync(videoId, sceneId, path, "Lần hai");
            var sceneAfterSecond = await WaitProcessedAsync(videoId, sceneId);
            Assert.Equal(2, sceneAfterSecond.Takes.Count);
            Assert.Single(sceneAfterSecond.Takes, x => x.IsSelected);
            var second = sceneAfterSecond.Takes.First(x => x.Id != first.Id);
            Assert.True(second.IsSelected);

            var select = await client.PostAsync($"/api/voice/{first.Id}/select", null);
            select.EnsureSuccessStatusCode();
            var reselected = (await select.Content.ReadFromJsonAsync<VoiceTakeDto>(Json))!;
            Assert.True(reselected.IsSelected);

            var sceneAfterReselect = await WaitProcessedAsync(videoId, sceneId);
            Assert.Single(sceneAfterReselect.Takes, x => x.IsSelected);
            Assert.True(sceneAfterReselect.Takes.First(x => x.Id == first.Id).IsSelected);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [SkippableFact]
    public async Task Sua_loi_doc_thi_isStale_dung_sua_lai_nhu_cu_thi_het_stale()
    {
        Skip.IfNot(HasFfmpeg(), "Máy không có FFmpeg");
        var (_, videoId, sceneId) = await CreateVideoAsync();
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.wav");
        await MakePaddedToneAsync(path, silenceSeconds: 0.2, toneSeconds: 1);

        try
        {
            var original = "Lời đọc gốc";
            await UploadVoiceAsync(videoId, sceneId, path, original);
            var scene = await WaitProcessedAsync(videoId, sceneId);
            var take = Assert.Single(scene.Takes);
            Assert.False(take.IsStale);

            // Sửa lời đọc của cảnh.
            var videoDto = (await client.GetFromJsonAsync<VideoDto>($"/api/videos/{videoId}", Json))!;
            videoDto.Scenes.First(s => s.Id == sceneId).Narration = "Lời đọc đã sửa";
            var request = new UpdateVideoRequest(videoDto.Version, videoDto.Title, videoDto.Stage, videoDto.PublishDate, videoDto.Scenes,
                videoDto.Caption, videoDto.Tags, videoDto.Facts, videoDto.Sources, videoDto.AiDraft, videoDto.Credits, videoDto.DoneChecks, videoDto.Posts, videoDto.SpeciesId, videoDto.HookType, videoDto.SeriesId, videoDto.EpisodeNo);
            await client.PutAsJsonAsync($"/api/videos/{videoId}", request, Json);

            var staleScene = (await client.GetFromJsonAsync<List<SceneVoiceDto>>($"/api/videos/{videoId}/voice", Json))!.First(x => x.SceneId == sceneId);
            Assert.True(staleScene.Takes.Single().IsStale);

            // Sửa lại như cũ.
            var videoDto2 = (await client.GetFromJsonAsync<VideoDto>($"/api/videos/{videoId}", Json))!;
            videoDto2.Scenes.First(s => s.Id == sceneId).Narration = original;
            var revert = new UpdateVideoRequest(videoDto2.Version, videoDto2.Title, videoDto2.Stage, videoDto2.PublishDate, videoDto2.Scenes,
                videoDto2.Caption, videoDto2.Tags, videoDto2.Facts, videoDto2.Sources, videoDto2.AiDraft, videoDto2.Credits, videoDto2.DoneChecks, videoDto2.Posts, videoDto2.SpeciesId, videoDto2.HookType, videoDto2.SeriesId, videoDto2.EpisodeNo);
            await client.PutAsJsonAsync($"/api/videos/{videoId}", revert, Json);

            var revertedScene = (await client.GetFromJsonAsync<List<SceneVoiceDto>>($"/api/videos/{videoId}/voice", Json))!.First(x => x.SceneId == sceneId);
            Assert.False(revertedScene.Takes.Single().IsStale);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [SkippableFact]
    public async Task Tep_chi_co_im_lang_bao_loi_va_lan_thu_tot_truoc_do_duoc_chon_lai()
    {
        Skip.IfNot(HasFfmpeg(), "Máy không có FFmpeg");
        var (_, videoId, sceneId) = await CreateVideoAsync();
        var goodPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.wav");
        var silentPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.wav");
        await MakePaddedToneAsync(goodPath, silenceSeconds: 0.2, toneSeconds: 1);
        await MakeSilenceAsync(silentPath, 2);

        try
        {
            await UploadVoiceAsync(videoId, sceneId, goodPath, "Lần tốt");
            var sceneGood = await WaitProcessedAsync(videoId, sceneId);
            var good = Assert.Single(sceneGood.Takes);

            await UploadVoiceAsync(videoId, sceneId, silentPath, "Lần im lặng");
            var sceneAfterSilence = await WaitProcessedAsync(videoId, sceneId);
            Assert.Equal(2, sceneAfterSilence.Takes.Count);
            var failed = sceneAfterSilence.Takes.First(x => x.Id != good.Id);
            Assert.Equal(MediaStatus.Failed, failed.Status);

            var reselectedGood = sceneAfterSilence.Takes.First(x => x.Id == good.Id);
            Assert.True(reselectedGood.IsSelected);
        }
        finally
        {
            File.Delete(goodPath);
            File.Delete(silentPath);
        }
    }
}
