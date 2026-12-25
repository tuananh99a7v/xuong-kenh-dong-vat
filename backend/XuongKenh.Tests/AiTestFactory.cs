using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using XuongKenh.Api.Services.Ai;

namespace XuongKenh.Tests;

/// <summary>ApiFactory có máy chủ Claude giả, máy chủ trang nguồn giả và đồng hồ giả, để kiểm sổ chi phí AI
/// và kiểm chứng câu khẳng định không gọi mạng thật, không phải chờ thật 15 phút cho đường Running quá hạn.</summary>
public sealed class AiTestFactory : ApiFactory
{
    public readonly FakeClaudeClient Claude = new();
    public readonly FakeHttpHandler Pages = new();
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
            services.AddHttpClient("SourceReader").ConfigurePrimaryHttpMessageHandler(() => Pages);
        });
    }
}
