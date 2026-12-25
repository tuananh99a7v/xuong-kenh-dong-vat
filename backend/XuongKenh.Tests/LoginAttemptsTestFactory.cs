using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using XuongKenh.Api.Services.Security;

namespace XuongKenh.Tests;

/// <summary>ApiFactory có cửa sổ khóa đăng nhập rất ngắn, để test "qua cửa sổ thì hết khóa" không phải chờ
/// 5 phút thật. SlidingWindowRateLimiterOptions của .NET chưa cho đổi sang TimeProvider nên không dùng được
/// đồng hồ giả như AuthTestFactory, phải thu nhỏ cửa sổ thật và chờ thật (ngắn) thay vì giả thời gian.</summary>
public sealed class LoginAttemptsTestFactory : ApiFactory
{
    public const int MaxFailures = 3;
    public static readonly TimeSpan Window = TimeSpan.FromMilliseconds(300);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<LoginAttempts>();
            services.AddSingleton(new LoginAttempts(MaxFailures, Window));
        });
    }
}
