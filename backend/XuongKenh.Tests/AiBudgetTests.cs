using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;
using XuongKenh.Api.Services.Ai;

namespace XuongKenh.Tests;

/// <summary>Sổ chi phí AI: giữ chỗ hạn mức, cộng tiền thật sau khi xong, không gọi Claude thật (máy chủ giả
/// qua AiTestFactory, docs/09 mục 1).</summary>
public class AiBudgetTests(AiTestFactory factory) : IClassFixture<AiTestFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private static int monthOffset;

    /// <summary>Mỗi test nhảy sang một tháng (giờ Việt Nam) riêng của chính nó: cả lớp dùng chung một
    /// database và một đồng hồ giả (IClassFixture), "tiền tháng này" của test trước không được lẫn sang
    /// test sau — bài học lặp lại từ các prompt trước về tài nguyên nền dùng chung.</summary>
    private DateTimeOffset NextMonth()
    {
        var now = factory.Clock.GetUtcNow().AddMonths(++monthOffset);
        factory.Clock.SetUtcNow(now);
        return now;
    }

    /// <summary>Luôn đăng nhập lại SAU khi đồng hồ đã nhảy tháng: phiên đăng nhập có hạn, tạo trước rồi mới
    /// nhảy đồng hồ tới hẳn tháng sau sẽ làm phiên đó hết hạn giữa chừng.</summary>
    private HttpClient Client() => factory.CreateClient();

    private async Task<Guid> ChannelIdAsync(HttpClient client) => (await client.GetFromJsonAsync<List<ChannelDto>>("/api/channels", Json))!.First().Id;

    private async Task SetBudgetAsync(decimal usd)
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AiBudgetService>().SetMonthlyBudgetAsync(usd, CancellationToken.None);
    }

    [Fact]
    public async Task Han_muc_con_du_thi_goi_duoc_va_ghi_dung_tien_that()
    {
        NextMonth();
        var client = Client();
        factory.Claude.Reset();
        factory.Claude.Respond = _ => new ClaudeReply("""[{"name":"Tên A","intro":"Giới thiệu"}]""", new ClaudeUsage(10_000, 0, 0, 2_000, 0));
        await SetBudgetAsync(5);

        var response = await client.PostAsJsonAsync("/api/ai/run", new { task = "names", channelId = await ChannelIdAsync(client) }, Json);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, factory.Claude.Calls);

        var usage = await client.GetFromJsonAsync<AiUsageDto>("/api/ai/usage", Json);
        var run = usage!.Recent.First();
        Assert.Equal(AiRunStatus.Done, run.Status);
        Assert.Equal(10_000, run.InputTokens);
        Assert.Equal(2_000, run.OutputTokens);
        Assert.Equal(0.08m, run.CostUsd); // 10.000 vào + 2.000 ra ở giá 4/20 mỗi triệu token (appsettings.json)
        Assert.True(run.PriceKnown);
    }

    [Fact]
    public async Task Han_muc_bang_khong_luon_chan_ke_ca_model_chua_ro_gia()
    {
        NextMonth();
        var client = Client();
        await SetBudgetAsync(0);

        var response = await client.PostAsJsonAsync("/api/ai/run", new { task = "names", channelId = await ChannelIdAsync(client) }, Json);
        Assert.Equal(HttpStatusCode.PaymentRequired, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("hạn mức", problem.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Het_han_muc_thi_bi_chan_khong_goi_claude()
    {
        NextMonth();
        var client = Client();
        factory.Claude.Reset();
        await SetBudgetAsync(0.0001m); // thấp hơn bất kỳ ước tính nào (MaxTokens ra ở giá 20 mỗi triệu đã hơn thế)

        var response = await client.PostAsJsonAsync("/api/ai/run", new { task = "names", channelId = await ChannelIdAsync(client) }, Json);
        Assert.Equal(HttpStatusCode.PaymentRequired, response.StatusCode);
        Assert.Equal(0, factory.Claude.Calls); // bị chặn thì không gọi
    }

    [Fact]
    public async Task Hai_lan_giu_cho_cung_luc_khi_con_it_han_muc_khong_cung_lot_qua()
    {
        NextMonth();
        await using var scope1 = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        await using var scope2 = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var budget1 = scope1.ServiceProvider.GetRequiredService<AiBudgetService>();
        var budget2 = scope2.ServiceProvider.GetRequiredService<AiBudgetService>();

        // Đọc trước (không ghi gì) số tiền một lần giữ chỗ sẽ tốn — phụ thuộc lịch sử các lần Names trước
        // đó trong cùng lớp test (IClassFixture dùng chung database), không đoán một con số cố định.
        var pricing = scope1.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<ClaudeOptions>>().Value.PricingFor("claude-opus-5-6");
        var estimate = await budget1.EstimateCostAsync(AiTask.Names, "câu lệnh ngắn", false, pricing, CancellationToken.None);
        await SetBudgetAsync(estimate * 1.5m); // đủ một lần nhưng không đủ hai lần

        var results = await Task.WhenAll(
            budget1.ReserveAsync(AiTask.Names, null, "claude-opus-5-6", "câu lệnh ngắn", false, CancellationToken.None),
            budget2.ReserveAsync(AiTask.Names, null, "claude-opus-5-6", "câu lệnh ngắn", false, CancellationToken.None));

        Assert.Single(results, x => x is not null);
        Assert.Single(results, x => x is null);
    }

    [Fact]
    public async Task Chep_dan_tu_tay_ghi_dong_thu_cong_tien_khong_khong_qua_han_muc()
    {
        NextMonth();
        var client = Client();
        await SetBudgetAsync(0); // hạn mức 0 vẫn phải cho dán tay, không qua đường gọi API nên không bị chặn
        factory.Claude.Reset();

        var response = await client.PostAsJsonAsync("/api/ai/run", new
        {
            task = "names", channelId = await ChannelIdAsync(client), answer = """[{"name":"Tên dán tay","intro":"Giới thiệu"}]""",
        }, Json);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, factory.Claude.Calls);

        var usage = await client.GetFromJsonAsync<AiUsageDto>("/api/ai/usage", Json);
        var run = usage!.Recent.First();
        Assert.Equal("thu-cong", run.Model);
        Assert.Equal(0m, run.CostUsd);
        Assert.Equal(AiRunStatus.Done, run.Status);
    }

    [Fact]
    public async Task Viec_Running_treo_qua_15_phut_coi_la_loi_nhung_van_giu_tien_uoc_tinh()
    {
        var start = NextMonth();
        await SetBudgetAsync(5);

        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stale = new AiRun
        {
            Id = Guid.CreateVersion7(start), Task = AiTask.Names, Model = "claude-opus-5-6", Status = AiRunStatus.Running,
            CostUsd = 1.2345m, CreatedAt = start,
        };
        db.AiRuns.Add(stale);
        await db.SaveChangesAsync();

        factory.Clock.SetUtcNow(start.AddMinutes(16));
        var budget = scope.ServiceProvider.GetRequiredService<AiBudgetService>();
        await budget.ReserveAsync(AiTask.Names, null, "claude-opus-5-6", "x", false, CancellationToken.None);

        await using var verify = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var refreshed = await verify.ServiceProvider.GetRequiredService<AppDbContext>().AiRuns.AsNoTracking().FirstAsync(x => x.Id == stale.Id);
        Assert.Equal(AiRunStatus.Failed, refreshed.Status);
        Assert.Equal(1.2345m, refreshed.CostUsd); // vẫn giữ tiền ước tính, không bị xóa về 0
        Assert.Contains("15 phút", refreshed.Error);
    }

    [Fact]
    public async Task Sua_han_muc_chi_chu_duoc_lam()
    {
        NextMonth();
        var client = Client();
        var editor = await factory.CreateClientAsAsync("bien-tap-ai", "MatKhauBienTapRatDai123", UserRole.Editor);
        var asEditor = await editor.PutAsJsonAsync("/api/ai/budget", new { monthlyUsd = 10 }, Json);
        Assert.Equal(HttpStatusCode.Forbidden, asEditor.StatusCode);

        var asOwner = await client.PutAsJsonAsync("/api/ai/budget", new { monthlyUsd = 10 }, Json);
        Assert.Equal(HttpStatusCode.NoContent, asOwner.StatusCode);

        var usage = await client.GetFromJsonAsync<AiUsageDto>("/api/ai/usage", Json);
        Assert.Equal(10m, usage!.MonthlyBudgetUsd);
    }
}
