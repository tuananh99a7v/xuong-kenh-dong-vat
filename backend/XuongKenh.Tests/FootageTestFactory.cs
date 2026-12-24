using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace XuongKenh.Tests;

/// <summary>ApiFactory có ba máy chủ giả, một cho mỗi kho cảnh, để test không bao giờ gọi dịch vụ thật.</summary>
public sealed class FootageTestFactory : ApiFactory
{
    public readonly FakeHttpHandler Pexels = new();
    public readonly FakeHttpHandler Pixabay = new();
    public readonly FakeHttpHandler Commons = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        // Khóa giả: đủ để IsEnabled trả true, không bao giờ thật sự rời máy (handler bị chặn trước khi ra mạng).
        builder.UseSetting("PEXELS_API_KEY", "khoa-gia-pexels");
        builder.UseSetting("PIXABAY_API_KEY", "khoa-gia-pixabay");
        builder.ConfigureServices(services =>
        {
            services.AddHttpClient("Pexels").ConfigurePrimaryHttpMessageHandler(() => Pexels);
            services.AddHttpClient("Pixabay").ConfigurePrimaryHttpMessageHandler(() => Pixabay);
            services.AddHttpClient("Commons").ConfigurePrimaryHttpMessageHandler(() => Commons);
        });
    }
}
