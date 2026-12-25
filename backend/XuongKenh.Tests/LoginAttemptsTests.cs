using System.Net;
using System.Net.Http.Json;

namespace XuongKenh.Tests;

/// <summary>Sai đủ số lần cho phép thì bị khóa (PartitionedRateLimiter, riêng theo tên và theo IP); đúng mật
/// khẩu ở giữa không gỡ khóa được (hạn chế của RateLimiter có sẵn: không có cách trả lại permit cho riêng một
/// khóa) nhưng qua khỏi cửa sổ thì permit tự đầy lại, không cần dọn tay.</summary>
public class LoginAttemptsTests(LoginAttemptsTestFactory factory) : IClassFixture<LoginAttemptsTestFactory>
{
    [Fact]
    public async Task Sai_du_so_lan_lien_tiep_thi_bi_khoa_qua_cua_so_thi_het_khoa()
    {
        factory.CreateClient(); // gọi một lần cho chắc chủ kênh đã được tạo sẵn (ApiFactory tự tạo lúc đăng nhập)
        var client = factory.CreateAnonymousClient();

        for (var i = 0; i < LoginAttemptsTestFactory.MaxFailures; i++)
        {
            var response = await client.PostAsJsonAsync("/api/auth/login",
                new { username = ApiFactory.OwnerUsername, password = "sai-mat-khau" });
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        var blocked = await client.PostAsJsonAsync("/api/auth/login",
            new { username = ApiFactory.OwnerUsername, password = ApiFactory.OwnerPassword });
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);

        await Task.Delay(LoginAttemptsTestFactory.Window + TimeSpan.FromMilliseconds(200));

        var afterWindow = await client.PostAsJsonAsync("/api/auth/login",
            new { username = ApiFactory.OwnerUsername, password = ApiFactory.OwnerPassword });
        Assert.Equal(HttpStatusCode.OK, afterWindow.StatusCode);
    }

    [Fact]
    public async Task Sai_ten_khac_tu_cung_dia_chi_cung_bi_khoa_theo_ip()
    {
        factory.CreateClient();
        var client = factory.CreateAnonymousClient();

        for (var i = 0; i < LoginAttemptsTestFactory.MaxFailures; i++)
        {
            var response = await client.PostAsJsonAsync("/api/auth/login",
                new { username = $"nguoi-la-{i}", password = "sai-mat-khau" });
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        var blocked = await client.PostAsJsonAsync("/api/auth/login",
            new { username = ApiFactory.OwnerUsername, password = ApiFactory.OwnerPassword });
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);

        await Task.Delay(LoginAttemptsTestFactory.Window + TimeSpan.FromMilliseconds(200));
    }
}
