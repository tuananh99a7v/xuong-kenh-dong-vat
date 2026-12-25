using System.Net.Http.Json;

namespace XuongKenh.Tests;

/// <summary>Đăng nhập qua một yêu cầu tự xưng X-Forwarded-Proto: https (như khi đi qua Tailscale/nginx)
/// phải nhận cookie Secure, để trình duyệt không gửi cookie đó qua một kết nối HTTP trần sau này.</summary>
public class ForwardedProtoTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Yeu_cau_tu_xung_https_qua_X_Forwarded_Proto_nhan_cookie_Secure()
    {
        factory.CreateClient(); // chủ kênh test được tự tạo khi đăng nhập lần đầu qua ApiFactory
        var client = factory.CreateAnonymousClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        var response = await client.PostAsJsonAsync("/api/auth/login", new { username = ApiFactory.OwnerUsername, password = ApiFactory.OwnerPassword });
        response.EnsureSuccessStatusCode();

        var setCookie = response.Headers.GetValues("Set-Cookie").First(x => x.StartsWith("xuong-kenh-phien=", StringComparison.Ordinal));
        Assert.Contains("; secure", setCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Yeu_cau_khong_tu_xung_https_khong_nhan_cookie_Secure()
    {
        factory.CreateClient(); // chủ kênh test được tự tạo khi đăng nhập lần đầu qua ApiFactory
        var client = factory.CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new { username = ApiFactory.OwnerUsername, password = ApiFactory.OwnerPassword });
        response.EnsureSuccessStatusCode();

        var setCookie = response.Headers.GetValues("Set-Cookie").First(x => x.StartsWith("xuong-kenh-phien=", StringComparison.Ordinal));
        Assert.DoesNotContain("; secure", setCookie, StringComparison.OrdinalIgnoreCase);
    }
}
