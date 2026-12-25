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
using XuongKenh.Api.Services.Render;

namespace XuongKenh.Tests;

public class EditEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private readonly HttpClient client = factory.CreateClient();

    private async Task<Guid> SeedMediaAsync(MediaStatus status = MediaStatus.Ready, int? durationMs = 5000, string sourceUrl = "https://example.org/clip")
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var id = Guid.CreateVersion7();
        db.MediaAssets.Add(new MediaAsset
        {
            Id = id, Kind = MediaKind.Video, Origin = MediaOrigin.Upload, Status = status, Title = "clip",
            FilePath = $"{id:N}"[..2] + $"/{id:N}.mp4", ContentType = "video/mp4", Bytes = 1000, DurationMs = durationMs,
            Author = "Ai đó", License = "CC BY", SourceUrl = sourceUrl, CreatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
        return id;
    }

    private async Task<(Guid ChannelId, VideoDto Video)> CreateVideoAsync()
    {
        var channelId = (await client.GetFromJsonAsync<List<ChannelDto>>("/api/channels", Json))!.First().Id;
        var created = await client.PostAsJsonAsync("/api/videos", new CreateVideoRequest(channelId, null), Json);
        var video = (await created.Content.ReadFromJsonAsync<VideoDto>(Json))!;
        return (channelId, video);
    }

    private Task<HttpResponseMessage> PutClipsAsync(Guid videoId, Guid sceneId, params ClipDto[] clips) =>
        client.PutAsJsonAsync($"/api/videos/{videoId}/scenes/{sceneId}/clips", clips.ToList(), Json);

    [Fact]
    public async Task Xoa_clip_khoi_canh_roi_doc_lai_dung_thu_tu_con_lai()
    {
        var (_, video) = await CreateVideoAsync();
        var sceneId = video.Scenes[0].Id;
        var a = await SeedMediaAsync();
        var b = await SeedMediaAsync();
        var c = await SeedMediaAsync();

        try
        {
            var put = await PutClipsAsync(video.Id, sceneId,
                new ClipDto(a, 0, 1000, ClipFit.Cover, 0.5, false),
                new ClipDto(b, 0, 1000, ClipFit.Cover, 0.5, false),
                new ClipDto(c, 0, 1000, ClipFit.Cover, 0.5, false));
            put.EnsureSuccessStatusCode();

            // Bỏ clip giữa (b).
            var again = await PutClipsAsync(video.Id, sceneId,
                new ClipDto(a, 0, 1000, ClipFit.Cover, 0.5, false),
                new ClipDto(c, 0, 1000, ClipFit.Cover, 0.5, false));
            again.EnsureSuccessStatusCode();

            var edit = await client.GetFromJsonAsync<EditDto>($"/api/videos/{video.Id}/edit", Json);
            var clips = edit!.Scenes.Single(x => x.SceneId == sceneId).Clips;
            Assert.Equal([a, c], clips.Select(x => x.AssetId));
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{video.Id}");
        }
    }

    [Fact]
    public async Task Hai_canh_khac_nhau_luu_clip_cung_luc_khong_mat_cua_nhau()
    {
        // "bach-tuoc-ba-tim" có kịch bản viết sẵn 7 cảnh.
        var channelId = (await client.GetFromJsonAsync<List<ChannelDto>>("/api/channels", Json))!.First().Id;
        var created = await client.PostAsJsonAsync("/api/videos", new CreateVideoRequest(channelId, "bach-tuoc-ba-tim"), Json);
        var video = (await created.Content.ReadFromJsonAsync<VideoDto>(Json))!;
        Assert.True(video.Scenes.Count >= 2);
        var sceneA = video.Scenes[0].Id;
        var sceneB = video.Scenes[1].Id;
        var clipA = await SeedMediaAsync();
        var clipB = await SeedMediaAsync();

        try
        {
            var taskA = PutClipsAsync(video.Id, sceneA, new ClipDto(clipA, 0, 1000, ClipFit.Cover, 0.5, false));
            var taskB = PutClipsAsync(video.Id, sceneB, new ClipDto(clipB, 0, 1000, ClipFit.Cover, 0.5, false));
            await Task.WhenAll(taskA, taskB);
            Assert.Equal(HttpStatusCode.OK, (await taskA).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await taskB).StatusCode);

            var edit = await client.GetFromJsonAsync<EditDto>($"/api/videos/{video.Id}/edit", Json);
            Assert.Single(edit!.Scenes.Single(x => x.SceneId == sceneA).Clips);
            Assert.Single(edit.Scenes.Single(x => x.SceneId == sceneB).Clips);
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{video.Id}");
        }
    }

    [Fact]
    public async Task Xoa_tep_dang_la_clip_tra_409_danh_sach_video_co_clipCredits()
    {
        var (_, video) = await CreateVideoAsync();
        var sceneId = video.Scenes[0].Id;
        var clip = await SeedMediaAsync(sourceUrl: "https://example.org/con-vat");

        try
        {
            (await PutClipsAsync(video.Id, sceneId, new ClipDto(clip, 0, 1000, ClipFit.Cover, 0.5, false))).EnsureSuccessStatusCode();

            var delete = await client.DeleteAsync($"/api/media/{clip}");
            Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);

            var list = await client.GetFromJsonAsync<List<VideoDto>>("/api/videos", Json);
            var mine = list!.Single(x => x.Id == video.Id);
            Assert.Contains(mine.ClipCredits, x => x.Link == "https://example.org/con-vat");
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{video.Id}");
        }
    }

    [Fact]
    public async Task Phu_de_tra_ve_dang_van_ban_khong_phai_JSON()
    {
        var (_, video) = await CreateVideoAsync();
        try
        {
            var response = await client.GetAsync($"/api/videos/{video.Id}/subtitles.srt");
            response.EnsureSuccessStatusCode();
            Assert.StartsWith("application/x-subrip", response.Content.Headers.ContentType!.MediaType);
            var text = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("\"", text);
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{video.Id}");
        }
    }

    [Fact]
    public async Task Don_dep_khong_dung_video_vua_sua_chi_don_video_lau_khong_sua()
    {
        var (_, freshVideo) = await CreateVideoAsync();
        var (_, staleVideo) = await CreateVideoAsync();
        var freshScene = freshVideo.Scenes[0].Id;
        var staleScene = staleVideo.Scenes[0].Id;

        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Giả một dòng scene_clips trỏ tới cảnh không còn (kịch bản đã đổi), cho cả video mới và video cũ.
        var asset = await SeedMediaAsync();
        var orphanSceneId = Guid.NewGuid();
        db.SceneClips.AddRange(
            new SceneClip { Id = Guid.CreateVersion7(), VideoId = freshVideo.Id, SceneId = orphanSceneId, SortOrder = 0, AssetId = asset, Fit = ClipFit.Cover },
            new SceneClip { Id = Guid.CreateVersion7(), VideoId = staleVideo.Id, SceneId = orphanSceneId, SortOrder = 0, AssetId = asset, Fit = ClipFit.Cover });
        await db.SaveChangesAsync();

        // Video cũ coi như 8 ngày không sửa; video mới vừa tạo nên còn mới.
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE videos SET updated_at = now() - interval '8 days' WHERE id = {staleVideo.Id}");

        try
        {
            var cleanup = scope.ServiceProvider.GetRequiredService<CleanupHandler>();
            var context = new JobContext(Guid.NewGuid(), null, "{}");
            await cleanup.RunAsync(context, CancellationToken.None);

            var remaining = await db.SceneClips.Where(x => x.AssetId == asset).Select(x => x.VideoId).ToListAsync();
            Assert.Contains(freshVideo.Id, remaining);
            Assert.DoesNotContain(staleVideo.Id, remaining);
            _ = freshScene;
            _ = staleScene;
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{freshVideo.Id}");
            await client.DeleteAsync($"/api/videos/{staleVideo.Id}");
        }
    }

    /// <summary>prompt 16 mục 6: nút "Đúng loài" đặt speciesOk true, đổi sang clip khác thì mất xác nhận —
    /// cơ chế reset nằm ở giao diện (clip mới luôn speciesOk:false), máy chủ chỉ cần lưu đúng giá trị gửi lên.</summary>
    [Fact]
    public async Task Danh_dau_dung_loai_duoc_luu_lai_doi_sang_clip_khac_thi_mat_xac_nhan()
    {
        var (_, video) = await CreateVideoAsync();
        var sceneId = video.Scenes[0].Id;
        var a = await SeedMediaAsync();
        var b = await SeedMediaAsync();

        try
        {
            var put = await PutClipsAsync(video.Id, sceneId, new ClipDto(a, 0, 1000, ClipFit.Cover, 0.5, true));
            put.EnsureSuccessStatusCode();
            var edit = (await put.Content.ReadFromJsonAsync<EditDto>(Json))!;
            Assert.True(edit.Scenes.Single(x => x.SceneId == sceneId).Clips.Single().SpeciesOk);

            // Đổi sang clip khác (asset b): giao diện luôn gửi speciesOk:false cho clip mới thêm.
            var swapped = await PutClipsAsync(video.Id, sceneId, new ClipDto(b, 0, 1000, ClipFit.Cover, 0.5, false));
            swapped.EnsureSuccessStatusCode();
            var editAfter = (await swapped.Content.ReadFromJsonAsync<EditDto>(Json))!;
            Assert.False(editAfter.Scenes.Single(x => x.SceneId == sceneId).Clips.Single().SpeciesOk);
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{video.Id}");
        }
    }
}
