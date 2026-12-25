using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;

namespace XuongKenh.Tests;

/// <summary>Máy chủ Claude giả và máy chủ trang nguồn giả (docs/09 mục 1): không gọi mạng thật.</summary>
public class ClaimsEndpointsTests(AiTestFactory factory) : IClassFixture<AiTestFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private readonly HttpClient client = factory.CreateClient();

    private async Task<(Guid VideoId, Guid SceneId)> SeedVideoAsync(string narration, string sourceUrl)
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var now = clock.GetUtcNow();
        var channelId = await db.Channels.Select(x => x.Id).FirstAsync();
        var sceneId = Guid.CreateVersion7(now);
        var video = new Video
        {
            Id = Guid.CreateVersion7(now), ChannelId = channelId, Title = "Video thử kiểm chứng",
            Scenes = [new Scene { Id = sceneId, Narration = narration }],
            Sources = [new SourceRef { Name = "Nguồn", Url = sourceUrl }],
            CreatedAt = now, UpdatedAt = now,
        };
        db.Videos.Add(video);
        await db.SaveChangesAsync();
        return (video.Id, sceneId);
    }

    private async Task<List<ClaimDto>> ClaimsOfAsync(Guid videoId) =>
        (await client.GetFromJsonAsync<List<ClaimDto>>($"/api/videos/{videoId}/claims", Json))!;

    [Fact]
    public async Task Cau_tra_loi_giong_nhau_qua_duong_API_va_duong_chep_dan_cho_ket_qua_giong_nhau()
    {
        factory.Pages.Respond = _ => FakeHttpHandler.Json(HttpStatusCode.OK,
            """<html><title>T</title><body><p>Bạch tuộc có ba trái tim và máu màu xanh.</p></body></html>""");
        var (videoId1, sceneId1) = await SeedVideoAsync("Bạch tuộc có ba trái tim.", "https://vi.example.org/bach-tuoc");
        var (videoId2, sceneId2) = await SeedVideoAsync("Bạch tuộc có ba trái tim.", "https://vi.example.org/bach-tuoc");

        var answerJson = JsonSerializer.Serialize(new[]
        {
            new { sceneId = sceneId1, text = "Bạch tuộc có ba trái tim.", sourceUrl = "https://vi.example.org/bach-tuoc", quote = "bạch tuộc có ba trái tim và máu màu xanh", verdict = "supported", note = "" },
        });
        factory.Claude.Reset();
        factory.Claude.Respond = _ => new XuongKenh.Api.Services.Ai.ClaudeReply(answerJson, new XuongKenh.Api.Services.Ai.ClaudeUsage(10, 0, 0, 10, 0));

        var channelId = (await client.GetFromJsonAsync<List<ChannelDto>>("/api/channels", Json))!.First().Id;
        var viaApi = await client.PostAsJsonAsync("/api/ai/run", new { task = "verify", channelId, videoId = videoId1 }, Json);
        Assert.Equal(HttpStatusCode.OK, viaApi.StatusCode);

        // Đường chép dán: cùng nguyên văn câu trả lời, nhưng sceneId phải khớp video thứ hai.
        var answerJsonForVideo2 = answerJson.Replace(sceneId1.ToString(), sceneId2.ToString());
        var viaPaste = await client.PostAsJsonAsync("/api/ai/run", new { task = "verify", channelId, videoId = videoId2, answer = answerJsonForVideo2 }, Json);
        Assert.Equal(HttpStatusCode.OK, viaPaste.StatusCode);

        var claims1 = await ClaimsOfAsync(videoId1);
        var claims2 = await ClaimsOfAsync(videoId2);
        var c1 = Assert.Single(claims1);
        var c2 = Assert.Single(claims2);
        Assert.Equal(c1.Verdict, c2.Verdict);
        Assert.Equal(c1.QuoteFound, c2.QuoteFound);
        Assert.Equal(c1.Quote, c2.Quote);
    }

    [Fact]
    public async Task Sua_loi_doc_mot_canh_chi_lam_cu_dong_cua_canh_do()
    {
        factory.Pages.Respond = _ => FakeHttpHandler.Json(HttpStatusCode.OK, """<html><title>T</title><body><p>Nội dung không liên quan lắm.</p></body></html>""");
        var (videoId, sceneId) = await SeedVideoAsync("Câu một chưa đổi.", "https://vi.example.org/khong-doi");

        await using (var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
            var now = clock.GetUtcNow();
            db.Claims.Add(new XuongKenh.Api.Domain.NarrationClaim
            {
                Id = Guid.CreateVersion7(now), VideoId = videoId, SceneId = sceneId, Text = "Câu một chưa đổi.",
                Verdict = Verdict.Supported, NarrationHash = XuongKenh.Api.Services.Text.NarrationHash("Câu một chưa đổi."), CreatedAt = now,
            });
            await db.SaveChangesAsync();
        }

        var claimsBefore = await ClaimsOfAsync(videoId);
        Assert.False(Assert.Single(claimsBefore).IsStale);

        // Sửa lời đọc của cảnh.
        await using (var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var video = await db.Videos.FirstAsync(x => x.Id == videoId);
            video.Scenes = [new Scene { Id = sceneId, Narration = "Câu một đã đổi." }];
            await db.SaveChangesAsync();
        }

        var claimsAfter = await ClaimsOfAsync(videoId);
        Assert.True(Assert.Single(claimsAfter).IsStale); // "Lời đã đổi, kiểm tra lại"
    }

    [Fact]
    public async Task Chap_nhan_mot_dong_ghi_gio_va_tra_ve_dung_dong_do()
    {
        var (videoId, sceneId) = await SeedVideoAsync("Câu cần chấp nhận.", "");
        Guid claimId;
        await using (var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
            var now = clock.GetUtcNow();
            var claim = new XuongKenh.Api.Domain.NarrationClaim
            {
                Id = Guid.CreateVersion7(now), VideoId = videoId, SceneId = sceneId, Text = "Câu cần chấp nhận.",
                Verdict = Verdict.Missing, NarrationHash = XuongKenh.Api.Services.Text.NarrationHash("Câu cần chấp nhận."), CreatedAt = now,
            };
            db.Claims.Add(claim);
            await db.SaveChangesAsync();
            claimId = claim.Id;
        }

        var accept = await client.PostAsync($"/api/claims/{claimId}/accept", null);
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);
        var dto = await accept.Content.ReadFromJsonAsync<ClaimDto>(Json);
        Assert.True(dto!.IsAccepted);
    }

    [Fact]
    public async Task Dan_chu_tay_cho_trang_khong_doc_tu_dong_duoc_luu_lai()
    {
        var response = await client.PutAsJsonAsync("/api/source-pages", new { url = "https://vi.example.org/dan-tay", text = "Chữ tôi tự dán vào." }, Json);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var saved = await db.SourcePages.AsNoTracking().FirstAsync(x => x.Url == "https://vi.example.org/dan-tay");
        Assert.Equal("Chữ tôi tự dán vào.", saved.Text);
        Assert.Equal(200, saved.HttpStatus);
    }
}
