using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Platforms;
using XuongKenh.Api.Services.Security;

namespace XuongKenh.Tests;

/// <summary>ApiFactory có máy chủ giả cho videos.list và YouTube Analytics (prompt 19).</summary>
public sealed class MetricsTestFactory : ApiFactory
{
    public readonly FakeHttpHandler YouTubeData = new();
    public readonly FakeHttpHandler YouTubeAnalytics = new();
    public readonly FakeYouTubeMetricsServer Metrics = new();

    public MetricsTestFactory()
    {
        YouTubeData.Respond = req => req.RequestUri!.AbsolutePath.EndsWith("/youtube/v3/videos", StringComparison.Ordinal)
            ? Metrics.HandleVideoList(req)
            : new HttpResponseMessage(System.Net.HttpStatusCode.NotFound);
        YouTubeAnalytics.Respond = req => Metrics.HandleAnalytics(req);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.AddHttpClient("YouTubeData").ConfigurePrimaryHttpMessageHandler(() => YouTubeData);
            services.AddHttpClient("YouTubeAnalytics").ConfigurePrimaryHttpMessageHandler(() => YouTubeAnalytics);
        });
    }

    /// <summary>Tài khoản YouTube Active cho kênh mặc định, khóa còn hạn lâu.</summary>
    public async Task<Guid> SeedActiveAccountAsync()
    {
        await using var scope = Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var vault = scope.ServiceProvider.GetRequiredService<TokenVault>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var now = clock.GetUtcNow();
        var channelId = await db.Channels.Select(x => x.Id).FirstAsync();

        var existing = await db.ConnectedAccounts.FirstOrDefaultAsync(x => x.ChannelId == channelId && x.Platform == Platform.YouTube);
        if (existing is not null) return existing.Id;

        var account = new ConnectedAccount
        {
            Id = Guid.CreateVersion7(now), ChannelId = channelId, Platform = Platform.YouTube,
            ExternalId = "UCtest", DisplayName = "Kênh thử", Scopes = [],
            AccessTokenEnc = vault.Protect("access-con-han"), RefreshTokenEnc = vault.Protect("refresh-con-han"),
            AccessExpiresAt = now.AddDays(1), Status = AccountStatus.Active, CreatedAt = now, UpdatedAt = now,
        };
        db.ConnectedAccounts.Add(account);
        await db.SaveChangesAsync();
        return account.Id;
    }
}
