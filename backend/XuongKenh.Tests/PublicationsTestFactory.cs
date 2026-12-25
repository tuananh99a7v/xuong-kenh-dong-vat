using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Platforms;
using XuongKenh.Api.Services.Security;

namespace XuongKenh.Tests;

/// <summary>ApiFactory có máy chủ YouTube giả (tải lên nối tiếp + videos.list/update), cửa sổ tải lên thu
/// nhỏ còn 256 KiB mỗi đoạn để không phải dựng tệp giả nhiều MB mới thấy nhiều đoạn.</summary>
public sealed class PublicationsTestFactory : ApiFactory
{
    public readonly FakeHttpHandler GoogleOAuth = new();
    public readonly FakeHttpHandler YouTubeData = new();
    public readonly FakeYouTubeServer YouTube = new();

    public PublicationsTestFactory() => YouTubeData.Respond = req => YouTube.Handle(req);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("GOOGLE_CLIENT_ID", "khoa-gia-id");
        builder.UseSetting("GOOGLE_CLIENT_SECRET", "khoa-gia-secret");
        builder.ConfigureServices(services =>
        {
            services.AddHttpClient("GoogleOAuth").ConfigurePrimaryHttpMessageHandler(() => GoogleOAuth);
            services.AddHttpClient("YouTubeData").ConfigurePrimaryHttpMessageHandler(() => YouTubeData);
            services.PostConfigure<GoogleOptions>(o => o.UploadChunkBytes = 256 * 1024);
        });
    }

    /// <summary>Tài khoản YouTube Active cho kênh mặc định, khóa còn hạn lâu (không cần máy chủ OAuth giả
    /// phục vụ gia hạn trong các test không cố tình thử đường gia hạn).</summary>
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
