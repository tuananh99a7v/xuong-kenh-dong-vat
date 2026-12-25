using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;

namespace XuongKenh.Tests;

/// <summary>Test đăng nhập, phân quyền và chống lệnh giả từ trang khác (docs/08).</summary>
public class AuthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private List<RouteEndpoint> ApiEndpoints() =>
        [.. factory.Services.GetRequiredService<IEnumerable<EndpointDataSource>>()
            .SelectMany(x => x.Endpoints).OfType<RouteEndpoint>()
            .Where(x => (x.RoutePattern.RawText ?? "").StartsWith("/api", StringComparison.Ordinal))];

    private static string FillRouteParams(string pattern) =>
        System.Text.RegularExpressions.Regex.Replace(pattern, @"\{[^}/]+\}", "00000000-0000-0000-0000-000000000001");

    private static HttpRequestMessage BuildRequest(string method, string path)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PUT" or "PATCH")
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        return request;
    }

    [Fact]
    public async Task Chua_dang_nhap_chi_dung_danh_sach_K_khong_tra_401()
    {
        var anon = factory.CreateAnonymousClient();
        List<string> unexpected = [];

        foreach (var endpoint in ApiEndpoints())
        {
            var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"];
            var allowsAnonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
            var path = FillRouteParams(endpoint.RoutePattern.RawText!);

            foreach (var method in methods)
            {
                var response = await anon.SendAsync(BuildRequest(method, path));
                var is401 = response.StatusCode == HttpStatusCode.Unauthorized;
                if (allowsAnonymous && is401) unexpected.Add($"{method} {path} đánh dấu K (AllowAnonymous) nhưng vẫn trả 401");
                if (!allowsAnonymous && !is401) unexpected.Add($"{method} {path} không đánh dấu K nhưng trả {response.StatusCode}, phải là 401");
            }
        }

        Assert.Empty(unexpected);
    }

    [Fact]
    public async Task Nguoi_phu_goi_duong_dan_chi_chu_kenh_deu_nhan_403()
    {
        var editor = await factory.CreateClientAsAsync("bien-tap-vien-test", "MatKhauBienTapRatDaiVaKho123", UserRole.Editor);
        var ownerOnly = ApiEndpoints()
            .Where(x => x.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(a => a.Policy == "Owner"))
            .ToList();
        Assert.NotEmpty(ownerOnly); // /api/users phải nằm trong danh sách, không thì test này không kiểm được gì

        foreach (var endpoint in ownerOnly)
        {
            var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"];
            var path = FillRouteParams(endpoint.RoutePattern.RawText!);
            foreach (var method in methods)
            {
                var response = await editor.SendAsync(BuildRequest(method, path));
                Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{method} {path} trả {response.StatusCode}, phải là 403");
            }
        }
    }

    [Fact]
    public async Task Origin_la_tra_403_origin_null_tra_403_dung_dia_chi_thi_qua()
    {
        var client = factory.CreateClient();
        var channel = (await client.GetFromJsonAsync<List<ChannelDto>>("/api/channels", Json))!.First();

        async Task<HttpStatusCode> PutWithOriginAsync(string? origin)
        {
            var request = new HttpRequestMessage(HttpMethod.Put, $"/api/channels/{channel.Id}") { Content = JsonContent.Create(channel, options: Json) };
            if (origin is not null) request.Headers.TryAddWithoutValidation("Origin", origin);
            return (await client.SendAsync(request)).StatusCode;
        }

        Assert.Equal(HttpStatusCode.Forbidden, await PutWithOriginAsync("https://trang-la.example"));
        Assert.Equal(HttpStatusCode.Forbidden, await PutWithOriginAsync("null"));

        var realOrigin = $"{client.BaseAddress!.Scheme}://{client.BaseAddress.Authority}";
        Assert.Equal(HttpStatusCode.OK, await PutWithOriginAsync(realOrigin));
        // Không có Origin (gọi bằng chương trình, không phải trình duyệt) vẫn qua.
        Assert.Equal(HttpStatusCode.OK, await PutWithOriginAsync(null));
    }
}
