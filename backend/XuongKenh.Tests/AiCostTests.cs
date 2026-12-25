using XuongKenh.Api.Services.Ai;

namespace XuongKenh.Tests;

/// <summary>prompt 17 tự kiểm mục 1: tính tiền theo token vào/ra và lượt tìm web.</summary>
public class AiCostTests
{
    private static readonly ModelPricing Pricing = new()
    {
        Model = "m", InputPerMillion = 4, OutputPerMillion = 20, CacheWritePerMillion = 5, CacheReadPerMillion = 0.4m, WebSearchPerThousand = 10,
    };

    [Fact]
    public void Muoi_nghin_token_vao_hai_nghin_token_ra_la_khong_phay_le_tam()
    {
        var usage = new ClaudeUsage(10_000, 0, 0, 2_000, 0);
        Assert.Equal(0.08m, AiCost.Calculate(Pricing, usage));
    }

    [Fact]
    public void Them_ba_lan_tim_web_la_khong_phay_muoi_mot()
    {
        var usage = new ClaudeUsage(10_000, 0, 0, 2_000, 3);
        Assert.Equal(0.11m, AiCost.Calculate(Pricing, usage));
    }

    [Fact]
    public void Model_chua_co_gia_tra_null_khong_doan()
    {
        Assert.Null(AiCost.Calculate(null, new ClaudeUsage(1, 0, 0, 1, 0)));
    }
}

public class ClaudeUsageTests
{
    [Fact]
    public void Cong_don_usage_qua_nhieu_luot_tam_dung()
    {
        var turn1 = new ClaudeUsage(InputTokens: 500, CacheWriteTokens: 10, CacheReadTokens: 0, OutputTokens: 80, WebSearches: 1);
        var turn2 = new ClaudeUsage(InputTokens: 50, CacheWriteTokens: 0, CacheReadTokens: 10, OutputTokens: 120, WebSearches: 2);
        var sum = ClaudeUsage.Zero.Add(turn1).Add(turn2);
        Assert.Equal(new ClaudeUsage(550, 10, 10, 200, 3), sum);
    }
}
