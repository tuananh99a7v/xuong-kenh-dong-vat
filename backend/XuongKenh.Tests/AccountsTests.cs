using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;
using XuongKenh.Api.Services.Security;

namespace XuongKenh.Tests;

/// <summary>Test với máy chủ Google giả (docs/09 mục 1): không bao giờ gọi Google thật.</summary>
public class AccountsTests(AccountsTestFactory factory) : IClassFixture<AccountsTestFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private const string FakeAccessToken = "ya29.fake-access-token-do-not-leak";
    private const string FakeRefreshToken = "1//fake-refresh-token-do-not-leak";

    private static readonly string[] AllScopes =
    [
        "https://www.googleapis.com/auth/youtube.upload",
        "https://www.googleapis.com/auth/youtube.force-ssl",
        "https://www.googleapis.com/auth/yt-analytics.readonly",
    ];

    private HttpClient NoRedirectClient() => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private async Task<Guid> ChannelIdAsync(HttpClient client)
    {
        var channels = await client.GetFromJsonAsync<List<ChannelDto>>("/api/channels");
        return channels!.First().Id;
    }

    private static (string State, string Cookie) ParseConnectResponse(HttpResponseMessage response)
    {
        var location = response.Headers.Location!.ToString();
        var query = HttpUtility.ParseQueryString(new Uri(location).Query);
        var cookie = response.Headers.GetValues("Set-Cookie").First(x => x.StartsWith("xuong-kenh-oauth=", StringComparison.Ordinal)).Split(';')[0];
        return (query["state"]!, cookie);
    }

    /// <summary>Một request tự tạo (không qua GetAsync) không tự thừa hưởng Cookie mặc định của client (tên
    /// header trùng thì ghi đè chứ không gộp); phải tự nối cookie đăng nhập với cookie phiên OAuth lại.</summary>
    private static HttpRequestMessage CallbackRequest(HttpClient client, string path, string flowCookie)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        var authCookie = client.DefaultRequestHeaders.GetValues("Cookie").First();
        request.Headers.Add("Cookie", $"{authCookie}; {flowCookie}");
        return request;
    }

    private void RespondTokenExchange(string[] grantedScopes)
    {
        factory.GoogleOAuth.Respond = req =>
        {
            if (!req.RequestUri!.AbsolutePath.EndsWith("/token", StringComparison.Ordinal))
                return FakeHttpHandler.Json(HttpStatusCode.NotFound, "{}");
            return FakeHttpHandler.Json(HttpStatusCode.OK, $$"""
                {"access_token":"{{FakeAccessToken}}","expires_in":3600,"refresh_token":"{{FakeRefreshToken}}","scope":"{{string.Join(' ', grantedScopes)}}"}
                """);
        };
        factory.YouTubeData.Respond = _ => FakeHttpHandler.Json(HttpStatusCode.OK,
            """{"items":[{"id":"UCfake123","snippet":{"title":"Kênh thử"}}]}""");
    }

    [Fact]
    public async Task Noi_thanh_cong_luu_khoa_da_ma_hoa()
    {
        RespondTokenExchange(AllScopes);
        var client = NoRedirectClient();
        var channelId = await ChannelIdAsync(client);

        var connect = await client.GetAsync($"/api/accounts/youTube/connect?channelId={channelId}");
        Assert.Equal(HttpStatusCode.Redirect, connect.StatusCode);
        var (state, cookie) = ParseConnectResponse(connect);

        var callback = CallbackRequest(client, $"/api/accounts/youTube/callback?code=fake-code-xyz&state={state}", cookie);
        var callbackResponse = await client.SendAsync(callback);
        Assert.Equal(HttpStatusCode.OK, callbackResponse.StatusCode);
        var account = await callbackResponse.Content.ReadFromJsonAsync<AccountDto>(Json);
        Assert.Equal("Kênh thử", account!.DisplayName);
        Assert.Equal("UCfake123", account.ExternalId);
        Assert.Equal(AccountStatus.Active, account.Status);

        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.ConnectedAccounts.AsNoTracking().FirstAsync(x => x.Id == account.Id);
        Assert.DoesNotContain(FakeAccessToken, row.AccessTokenEnc, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeRefreshToken, row.RefreshTokenEnc, StringComparison.Ordinal);
        var vault = scope.ServiceProvider.GetRequiredService<TokenVault>();
        Assert.Equal(FakeAccessToken, vault.Unprotect(row.AccessTokenEnc));
    }

    [Fact]
    public async Task State_sai_tra_400()
    {
        RespondTokenExchange(AllScopes);
        var client = NoRedirectClient();
        var channelId = await ChannelIdAsync(client);

        var connect = await client.GetAsync($"/api/accounts/youTube/connect?channelId={channelId}");
        var (_, cookie) = ParseConnectResponse(connect);

        var callback = CallbackRequest(client, "/api/accounts/youTube/callback?code=fake-code&state=sai-roi", cookie);
        var response = await client.SendAsync(callback);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Thieu_quyen_bao_dung_quyen_thieu()
    {
        RespondTokenExchange([AllScopes[0]]); // chỉ cấp 1 trên 3 quyền
        var client = NoRedirectClient();
        var channelId = await ChannelIdAsync(client);

        var connect = await client.GetAsync($"/api/accounts/youTube/connect?channelId={channelId}");
        var (state, cookie) = ParseConnectResponse(connect);

        var callback = CallbackRequest(client, $"/api/accounts/youTube/callback?code=fake-code&state={state}", cookie);
        var response = await client.SendAsync(callback);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("force-ssl", body, StringComparison.Ordinal);
        Assert.Contains("analytics", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Log_khong_co_token_ma_hay_khoa_bi_mat()
    {
        const string code = "fake-code-khong-duoc-len-log";
        var capture = new CapturingLoggerProvider();
        await using var logged = factory.WithWebHostBuilder(builder =>
            builder.ConfigureLogging(logging =>
            {
                logging.SetMinimumLevel(LogLevel.Trace);
                logging.AddProvider(capture);
            }));

        RespondTokenExchange(AllScopes);
        var client = logged.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var channelId = await ChannelIdAsync(client);

        var connect = await client.GetAsync($"/api/accounts/youTube/connect?channelId={channelId}");
        var (state, cookie) = ParseConnectResponse(connect);
        var callback = CallbackRequest(client, $"/api/accounts/youTube/callback?code={code}&state={state}", cookie);
        var response = await client.SendAsync(callback);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        foreach (var line in capture.Lines)
        {
            Assert.DoesNotContain(code, line, StringComparison.Ordinal);
            Assert.DoesNotContain(FakeAccessToken, line, StringComparison.Ordinal);
            Assert.DoesNotContain(FakeRefreshToken, line, StringComparison.Ordinal);
            Assert.DoesNotContain("khoa-gia-secret", line, StringComparison.Ordinal);
        }
    }
}
