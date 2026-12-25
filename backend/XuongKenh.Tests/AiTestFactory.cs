using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using XuongKenh.Api.Services.Ai;

namespace XuongKenh.Tests;

/// <summary>ApiFactory có máy chủ Claude giả và đồng hồ giả, để kiểm sổ chi phí AI không gọi mạng thật và
/// không phải chờ thật 15 phút cho đường Running quá hạn.</summary>
public sealed class AiTestFactory : ApiFactory
{
    public readonly FakeClaudeClient Claude = new();
    public readonly FakeTimeProvider Clock = new(DateTimeOffset.UtcNow);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IClaudeClient>();
            services.AddSingleton<IClaudeClient>(Claude);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }
}
