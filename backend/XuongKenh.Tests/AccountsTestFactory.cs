using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace XuongKenh.Tests;

/// <summary>ApiFactory có máy chủ giả cho OAuth của Google và YouTube Data API, để test không bao giờ
/// gọi Google thật (docs/09 mục 1).</summary>
public sealed class AccountsTestFactory : ApiFactory
{
    public readonly FakeHttpHandler GoogleOAuth = new();
    public readonly FakeHttpHandler YouTubeData = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("GOOGLE_CLIENT_ID", "khoa-gia-id");
        builder.UseSetting("GOOGLE_CLIENT_SECRET", "khoa-gia-secret");
        builder.ConfigureServices(services =>
        {
            services.AddHttpClient("GoogleOAuth").ConfigurePrimaryHttpMessageHandler(() => GoogleOAuth);
            services.AddHttpClient("YouTubeData").ConfigurePrimaryHttpMessageHandler(() => YouTubeData);
        });
    }
}
