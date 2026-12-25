using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Services.Security;

namespace XuongKenh.Tests;

/// <summary>Riêng một lớp, một database sạch (không test nào khác trong lớp này gọi CreateClient() để tự
/// tạo chủ kênh), để kiểm đúng "20 yêu cầu tạo chủ kênh cùng lúc chỉ một cái thành công".</summary>
public class OwnerSetupRaceTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Hai_muoi_yeu_cau_tao_chu_kenh_cung_luc_dung_mot_cai_thanh_cong()
    {
        var code = factory.Services.GetRequiredService<OwnerSetupCode>().Code;
        var client = factory.CreateAnonymousClient();

        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => client.PostAsJsonAsync("/api/auth/setup",
            new { code, username = $"chu-kenh-{i}", displayName = $"Chủ kênh {i}", password = "MatKhauRatDaiTrenMuoiKyTuChacChan" })));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(19, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }
}
