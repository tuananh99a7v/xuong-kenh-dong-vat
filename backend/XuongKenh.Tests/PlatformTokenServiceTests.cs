using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Platforms;
using XuongKenh.Api.Services.Security;

namespace XuongKenh.Tests;

/// <summary>Khóa theo tài khoản (pg_advisory_xact_lock) để nhiều yêu cầu cùng lúc gần hết hạn chỉ gia hạn
/// đúng một lần, và invalid_grant chuyển tài khoản sang NeedsLogin.</summary>
public class PlatformTokenServiceTests(AccountsTestFactory factory) : IClassFixture<AccountsTestFactory>
{
    private async Task<Guid> SeedExpiringAccountAsync()
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var vault = scope.ServiceProvider.GetRequiredService<TokenVault>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var now = clock.GetUtcNow();
        // Kênh riêng cho mỗi test: connected_accounts có chỉ mục duy nhất (channel_id, platform), dùng
        // chung kênh mặc định giữa các test trong lớp này sẽ đụng khóa của nhau.
        var channel = new Channel { Id = Guid.CreateVersion7(now), CreatedAt = now };
        db.Channels.Add(channel);

        var account = new ConnectedAccount
        {
            Id = Guid.CreateVersion7(now), ChannelId = channel.Id, Platform = Platform.YouTube,
            ExternalId = "UCold", DisplayName = "Kênh cũ", Scopes = [],
            AccessTokenEnc = vault.Protect("access-cu"), RefreshTokenEnc = vault.Protect("refresh-cu"),
            AccessExpiresAt = now.AddSeconds(30), Status = AccountStatus.Active, CreatedAt = now, UpdatedAt = now,
        };
        db.ConnectedAccounts.Add(account);
        await db.SaveChangesAsync();
        return account.Id;
    }

    [Fact]
    public async Task Muoi_lenh_cung_luc_khoa_sap_het_han_chi_gia_han_mot_lan()
    {
        var accountId = await SeedExpiringAccountAsync();
        var calls = 0;

        factory.GoogleOAuth.Respond = req =>
        {
            if (req.RequestUri!.AbsolutePath.EndsWith("/token", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref calls);
                Thread.Sleep(50); // giữ khóa đủ lâu để các lệnh khác chắc chắn phải chờ, không chạy tình cờ nối tiếp
                return FakeHttpHandler.Json(System.Net.HttpStatusCode.OK,
                    """{"access_token":"access-moi","expires_in":3600,"scope":"https://www.googleapis.com/auth/youtube.upload"}""");
            }
            return FakeHttpHandler.Json(System.Net.HttpStatusCode.NotFound, "{}");
        };

        var tasks = Enumerable.Range(0, 10).Select(async _ =>
        {
            await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tokens = scope.ServiceProvider.GetRequiredService<PlatformTokenService>();
            var account = await db.ConnectedAccounts.FirstAsync(x => x.Id == accountId);
            return await tokens.GetAccessTokenAsync(account, CancellationToken.None);
        });
        var results = await Task.WhenAll(tasks);

        Assert.Equal(1, calls);
        Assert.All(results, r => Assert.Equal("access-moi", r));
    }

    [Fact]
    public async Task Invalid_grant_chuyen_tai_khoan_sang_NeedsLogin()
    {
        var accountId = await SeedExpiringAccountAsync();
        factory.GoogleOAuth.Respond = _ => FakeHttpHandler.Json(System.Net.HttpStatusCode.BadRequest,
            """{"error":"invalid_grant","error_description":"Token has been expired or revoked."}""");

        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var tokens = scope.ServiceProvider.GetRequiredService<PlatformTokenService>();
        var account = await db.ConnectedAccounts.FirstAsync(x => x.Id == accountId);

        await Assert.ThrowsAsync<PlatformNeedsLoginException>(() => tokens.GetAccessTokenAsync(account, CancellationToken.None));

        var reloaded = await db.ConnectedAccounts.AsNoTracking().FirstAsync(x => x.Id == accountId);
        Assert.Equal(AccountStatus.NeedsLogin, reloaded.Status);
    }
}
