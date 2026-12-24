using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace XuongKenh.Tests;

/// <summary>ApiFactory có một máy chủ giả cho Azure Speech, để test không bao giờ gọi Azure thật.</summary>
public sealed class TtsTestFactory : ApiFactory
{
    public readonly FakeHttpHandler Azure = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("AZURE_SPEECH_KEY", "khoa-gia-azure");
        builder.UseSetting("AZURE_SPEECH_REGION", "southeastasia");
        builder.ConfigureServices(services =>
        {
            services.AddHttpClient("AzureTts").ConfigurePrimaryHttpMessageHandler(() => Azure);
        });
    }
}
