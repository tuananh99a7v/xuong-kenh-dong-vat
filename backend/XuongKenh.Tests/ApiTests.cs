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
        var created = await client.PostAsJsonAsync("/api/videos", new CreateVideoRequest(null), Json);
        created.EnsureSuccessStatusCode();
        var video = (await created.Content.ReadFromJsonAsync<VideoDto>(Json))!;

        try
        {
            var request = new UpdateVideoRequest(video.Version, "Tên mới", video.Stage, video.PublishDate, video.Scenes,
                video.Caption, video.Tags, video.Facts, video.Sources, video.AiDraft, video.Credits, video.DoneChecks, video.Posts);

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

    private record HealthDto(string Status);
}
