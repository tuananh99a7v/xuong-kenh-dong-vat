using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace XuongKenh.Tests;

/// <summary>ApiFactory có máy chủ trang nguồn giả và đồng hồ giả, để kiểm nhớ 7 ngày không phải chờ thật.</summary>
public sealed class SourceReaderTestFactory : ApiFactory
{
    public readonly FakeHttpHandler Pages = new();
    public readonly FakeTimeProvider Clock = new(DateTimeOffset.UtcNow);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.AddHttpClient("SourceReader").ConfigurePrimaryHttpMessageHandler(() => Pages);
        });
    }
}
