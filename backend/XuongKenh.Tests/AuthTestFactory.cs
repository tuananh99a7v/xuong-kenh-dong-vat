using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace XuongKenh.Tests;

/// <summary>ApiFactory có đồng hồ giả, để test chỗ nhớ 1 phút của phiên đăng nhập không phải chờ thật.</summary>
public sealed class AuthTestFactory : ApiFactory
{
    public readonly FakeTimeProvider Clock = new(DateTimeOffset.UtcNow);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }
}
