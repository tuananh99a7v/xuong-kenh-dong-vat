using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;

namespace XuongKenh.Tests;

public class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // Phải khớp với ConfigureHttpJsonOptions trong Program.cs để enum đọc/ghi ra chữ thường đúng kiểu.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private readonly HttpClient client = factory.CreateClient();

    [Fact]
    public async Task Health_tra_ve_ok()
    {
        var body = await client.GetFromJsonAsync<HealthDto>("/api/health", Json);
        Assert.Equal("ok", body!.Status);
    }

    [Fact]
    public async Task Co_du_62_y_tuong_goc_va_10_kich_ban()
    {
        var ideas = await client.GetFromJsonAsync<List<IdeaDto>>("/api/ideas", Json);
        Assert.Equal(62, ideas!.Count(x => x.Origin == IdeaOrigin.Seed));

        var scriptIds = await client.GetFromJsonAsync<List<string>>("/api/scripts/ids", Json);
        Assert.Equal(10, scriptIds!.Count);
    }

    [Fact]
    public async Task Sua_video_bang_version_cu_tra_409()
    {
        var channelId = await FirstChannelIdAsync();
        var created = await client.PostAsJsonAsync("/api/videos", new CreateVideoRequest(channelId, null), Json);
        created.EnsureSuccessStatusCode();
        var video = (await created.Content.ReadFromJsonAsync<VideoDto>(Json))!;

        try
        {
            var request = new UpdateVideoRequest(video.Version, "Tên mới", video.Stage, video.PublishDate, video.Scenes,
                video.Caption, video.Tags, video.Facts, video.Sources, video.AiDraft, video.Credits, video.DoneChecks, video.Posts, video.SpeciesId, video.HookType, video.SeriesId, video.EpisodeNo);

            var first = await client.PutAsJsonAsync($"/api/videos/{video.Id}", request, Json);
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);

            var stale = await client.PutAsJsonAsync($"/api/videos/{video.Id}", request, Json);
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{video.Id}");
        }
    }

    [Fact]
    public async Task Luu_video_roi_doc_lai_ma_canh_khong_doi()
    {
        var channelId = await FirstChannelIdAsync();
        var created = await client.PostAsJsonAsync("/api/videos", new CreateVideoRequest(channelId, null), Json);
        var video = (await created.Content.ReadFromJsonAsync<VideoDto>(Json))!;

        try
        {
            Assert.All(video.Scenes, s => Assert.NotEqual(Guid.Empty, s.Id));
            var originalIds = video.Scenes.Select(x => x.Id).ToList();

            var request = new UpdateVideoRequest(video.Version, "Tên khác", video.Stage, video.PublishDate, video.Scenes,
                video.Caption, video.Tags, video.Facts, video.Sources, video.AiDraft, video.Credits, video.DoneChecks, video.Posts, video.SpeciesId, video.HookType, video.SeriesId, video.EpisodeNo);
            var saved = await client.PutAsJsonAsync($"/api/videos/{video.Id}", request, Json);
            saved.EnsureSuccessStatusCode();

            var reloaded = (await client.GetFromJsonAsync<VideoDto>($"/api/videos/{video.Id}", Json))!;
            Assert.Equal(originalIds, reloaded.Scenes.Select(x => x.Id));
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{video.Id}");
        }
    }

    [Fact]
    public async Task Hai_video_cung_kich_ban_co_ma_canh_khac_nhau()
    {
        var channelId = await FirstChannelIdAsync();
        var ideaId = (await client.GetFromJsonAsync<List<string>>("/api/scripts/ids", Json))!.First();

        var a = await client.PostAsJsonAsync("/api/videos", new CreateVideoRequest(channelId, ideaId), Json);
        var b = await client.PostAsJsonAsync("/api/videos", new CreateVideoRequest(channelId, ideaId), Json);
        var videoA = (await a.Content.ReadFromJsonAsync<VideoDto>(Json))!;
        var videoB = (await b.Content.ReadFromJsonAsync<VideoDto>(Json))!;

        try
        {
            Assert.Equal(videoA.Scenes.Select(x => x.Narration), videoB.Scenes.Select(x => x.Narration));
            Assert.Empty(videoA.Scenes.Select(x => x.Id).Intersect(videoB.Scenes.Select(x => x.Id)));
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{videoA.Id}");
            await client.DeleteAsync($"/api/videos/{videoB.Id}");
        }
    }

    [Fact]
    public async Task Kich_ban_Claude_viet_co_ma_cho_tung_canh()
    {
        var channelId = await FirstChannelIdAsync();
        var created = await client.PostAsJsonAsync("/api/videos", new CreateVideoRequest(channelId, null), Json);
        var video = (await created.Content.ReadFromJsonAsync<VideoDto>(Json))!;

        try
        {
            var answer = "```json\n" + JsonSerializer.Serialize(new
            {
                scenes = new[] { "Một", "Hai", "Ba" }.Select(x => new { narration = x, onScreenText = x, footage = "cảnh", keyword = "gecko" }),
                caption = "Mô tả",
                tags = "#dongvat",
            }) + "\n```";
            var result = await client.PostAsJsonAsync("/api/ai/run",
                new AiRequest(AiTask.Script, channelId, video.Id, null, answer), Json);
            result.EnsureSuccessStatusCode();
            var body = await result.Content.ReadFromJsonAsync<AiResult>(Json);

            Assert.Equal(3, body!.Video!.Scenes.Count);
            Assert.All(body.Video.Scenes, s => Assert.NotEqual(Guid.Empty, s.Id));
            Assert.Equal(body.Video.Scenes.Count, body.Video.Scenes.Select(x => x.Id).Distinct().Count());
        }
        finally
        {
            await client.DeleteAsync($"/api/videos/{video.Id}");
        }
    }

    private async Task<Guid> FirstChannelIdAsync() =>
        (await client.GetFromJsonAsync<List<ChannelDto>>("/api/channels", Json))!.First().Id;

    private record HealthDto(string Status);
}
